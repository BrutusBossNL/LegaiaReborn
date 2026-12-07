"""Build local language mods from the verified Legaia 2 US disc."""

import argparse
import fnmatch
import hashlib
import importlib.util
import json
import re
import shutil
import struct
import tempfile
from pathlib import Path


DISC_SHA256 = "9fa056d862ea59c187827723da00923b9935330e8ee09abdecb3b6714a725b7c"
SECTOR = 2048
MAX_RESOURCE = 16 * 1024 * 1024
MAX_CATALOG = 32 * 1024 * 1024
MAX_FIELD_TEXT = 2 * 1024 * 1024
BOOT_TEXT_MAGIC = b"LRBTEXT1"
BOOT_FILE_TO_RAM = 0xff000
BOOT_TEXT_TABLES = (
    ("item", 0x37f1e0, 250, 24, 0x37e168, 0x37f1e0),
    ("arts", 0x30ba38, 420, 4, 0x390200, 0x393600),
    ("arts", 0x30c0c8, 370, 4, 0x390200, 0x393600),
)
EV_HEADER = struct.Struct("<4sI4sII4sII")
EV_SECTION = struct.Struct("<4sII")
FIELD = re.compile(r"data/field/[a-z0-9_/]+\.lzs")
BATTLE = re.compile(r"data/battle/[a-z0-9_/]+\.dat")
COMPONENT = re.compile(r"[a-z0-9_~-]+")
FIELD_COMMAND = re.compile(rb"/[a-zA-Z0-9]{1,14}/")
FIELD_LETTER = re.compile(rb"[A-Za-z]")


def read_at(stream, offset, length):
    stream.seek(offset)
    data = stream.read(length)
    if len(data) != length:
        raise ValueError("Unexpected end of image.")
    return data


def iso_extent(record):
    sector, sector_be, size, size_be = struct.unpack_from("<I4sI4s", record, 2)
    if sector != int.from_bytes(sector_be, "big") or size != int.from_bytes(size_be, "big"):
        raise ValueError("Inconsistent ISO directory record.")
    return sector * SECTOR, size


def root_extents(disc, wanted=frozenset({"FS.DIR", "FS.BIN", "FS1.BIN", "FS2.BIN"}), *, records=False):
    pvd = read_at(disc, 16 * SECTOR, SECTOR)
    if pvd[:7] != b"\x01CD001\x01":
        raise ValueError("Unsupported ISO volume.")
    offset, size = iso_extent(pvd[156:190])
    if not 0 < size <= SECTOR * 16:
        raise ValueError("Unsupported root directory size.")
    root = read_at(disc, offset, size)
    entries = {}
    cursor = 0
    while cursor < len(root):
        length = root[cursor]
        if length == 0:
            cursor += SECTOR - cursor % SECTOR
            continue
        record = root[cursor:cursor + length]
        if len(record) < 34 or cursor % SECTOR + length > SECTOR or not 1 <= record[32] <= len(record) - 33:
            raise ValueError("Malformed ISO directory entry.")
        name = record[33:33 + record[32]].decode("ascii").split(";")[0].upper()
        if name in wanted:
            if name in entries or record[25] & 0x82:
                raise ValueError("Unexpected archive extent.")
            extent = iso_extent(record)
            entries[name] = (*extent, offset + cursor) if records else extent
        cursor += length
    if entries.keys() != wanted:
        raise ValueError("Disc is missing an expected root file.")
    return entries


def crypt_archive_directory(directory):
    version, extensions, table = struct.unpack_from("<IHH", directory)
    if version != 2 or not 16 + 4 * extensions <= table <= len(directory) - 16:
        raise ValueError("Invalid archive directory header.")
    key = (0x6E6B7270 * (extensions ^ table)) & 0xffffffff
    for offset in range(16, len(directory) - 3, 4):
        word, = struct.unpack_from("<I", directory, offset)
        struct.pack_into("<I", directory, offset, word ^ key)
        key = (key * 5 + 1) & 0xffffffff
    return extensions, table


def archive_index(disc, resource_names=None, *, records=False):
    extents = root_extents(disc)
    directory_offset, directory_size = extents["FS.DIR"]
    if not 16 <= directory_size <= 1024 * 1024:
        raise ValueError("Invalid archive directory size.")
    directory = bytearray(read_at(disc, directory_offset, directory_size))
    extensions, table = crypt_archive_directory(directory)

    def name_at(offset, length, allow_empty=False):
        name = directory[offset:offset + length][::-1].rstrip(b"\0").decode("ascii").lower()
        if not (allow_empty and not name) and not COMPONENT.fullmatch(name):
            raise ValueError("Invalid archive path component.")
        return name

    suffixes = [name_at(16 + 4 * i, 4, allow_empty=True) for i in range(extensions)]
    parts = []
    virtual = 0
    for name in ("FS.BIN", "FS1.BIN", "FS2.BIN"):
        physical, size = extents[name]
        if not size or size % SECTOR:
            raise ValueError("Archive volume is not sector aligned.")
        parts.append((virtual, virtual + size // SECTOR, physical))
        virtual += size // SECTOR

    index = {}
    entries = {}
    seen = set()

    def walk(cursor, prefix, end, depth):
        if depth > 16 or cursor + 16 > end:
            raise ValueError("Invalid archive directory tree.")
        directories, files, count = struct.unpack_from("<HHI", directory, cursor + 8)
        cursor += 16
        subtree_end = cursor + count * 16
        if subtree_end > end or cursor + files * 16 > subtree_end:
            raise ValueError("Invalid archive subtree size.")
        for offset in range(cursor, cursor + files * 16, 16):
            suffix, sectors, start = struct.unpack_from("<HHI", directory, offset + 8)
            if suffix >= len(suffixes) or start + sectors > virtual:
                raise ValueError("Invalid archive file entry.")
            name = prefix + name_at(offset, 8)
            if suffixes[suffix]:
                name += "." + suffixes[suffix]
            if name in seen:
                raise ValueError("Duplicate archive file name.")
            seen.add(name)
            eligible = records or ((BATTLE.fullmatch(name) or FIELD.fullmatch(name)) if resource_names is None else name in resource_names)
            if sectors and eligible:
                for first, last, physical in parts:
                    if first <= start < start + sectors <= last and sectors * SECTOR <= MAX_RESOURCE:
                        index[name] = (physical + (start - first) * SECTOR, sectors * SECTOR)
                        if records:
                            entries[name] = offset
                        break
        cursor += files * 16
        for _ in range(directories):
            if cursor + 16 > subtree_end:
                raise ValueError("Truncated archive directory.")
            child_prefix = prefix + name_at(cursor, 8) + "/"
            if child_prefix in seen:
                raise ValueError("Duplicate archive directory name.")
            seen.add(child_prefix)
            cursor = walk(cursor, child_prefix, subtree_end, depth + 1)
        if cursor != subtree_end:
            raise ValueError("Archive directory count mismatch.")
        return cursor

    walk(table, "", len(directory), 0)
    return (index, directory, entries) if records else index


def parse_battle(data):
    if len(data) < EV_HEADER.size:
        raise ValueError("Truncated EV header.")
    magic, size, first, first_offset, first_count, tag, start, count = EV_HEADER.unpack_from(data)
    marker = EV_HEADER.size + count * 4
    if (magic, first, first_count, tag) != (b"EV\x03\0", b"1st\x01", 0, b"MSG\x01"):
        raise ValueError("Unsupported EV sections.")
    if not 0 < count <= 4096 or not marker + 8 == start == first_offset or not start < size <= len(data):
        raise ValueError("Invalid EV message table.")
    if data[marker:marker + 4] != b"___\0" or struct.unpack_from("<I", data, marker + 4)[0] != size:
        raise ValueError("Invalid EV end marker.")
    offsets = struct.unpack_from(f"<{count}I", data, EV_HEADER.size)
    if offsets[0] != start or any(a >= b for a, b in zip(offsets, (*offsets[1:], size))):
        raise ValueError("Invalid EV message offsets.")
    messages = []
    for offset, end in zip(offsets, (*offsets[1:], size)):
        text, separator, padding = data[offset:end].partition(b"\0")
        if not separator or any(padding):
            raise ValueError("Unexpected bytes between EV messages.")
        messages.append(text)
    return start, messages


def editable_line(line):
    return line and all(32 <= byte <= 126 and byte not in (47, 92) for byte in line)


def rebuild_battle(original, changes):
    start, messages = parse_battle(original)
    if not isinstance(changes, list) or not changes:
        raise ValueError("Battle changes must be a non-empty list.")
    seen = set()
    lines = [message.split(b"\n") for message in messages]
    for change in changes:
        message, line, text = (change[key] for key in ("message", "line", "text"))
        if type(message) is not int or type(line) is not int or not (
                0 <= message < len(lines) and 0 <= line < len(lines[message])):
            raise ValueError("Unknown battle message line.")
        if (message, line) in seen or not isinstance(text, str):
            raise ValueError("Duplicate or invalid battle change.")
        seen.add((message, line))
        encoded = text.encode("ascii")
        source = lines[message][line]
        if not editable_line(source) or not editable_line(encoded) or len(encoded) > max(len(source), 80):
            raise ValueError("Battle replacement must be a printable ASCII line within the byte limit.")
        lines[message][line] = encoded

    updated = bytearray(original[:start])
    for message, message_lines in enumerate(lines):
        struct.pack_into("<I", updated, EV_HEADER.size + 4 * message, len(updated))
        updated.extend(b"\n".join(message_lines) + b"\0")
    updated.extend(b"\0" * (-len(updated) % 4))
    if len(updated) > len(original):
        raise ValueError("Updated battle archive exceeds its original disc allocation.")
    struct.pack_into("<I", updated, 4, len(updated))
    struct.pack_into("<I", updated, start - 4, len(updated))
    updated = updated.ljust(len(original), b"\0")
    if parse_battle(updated)[1] != [b"\n".join(parts) for parts in lines]:
        raise ValueError("EV round-trip check failed.")
    return updated


def load_field_codec():
    spec = importlib.util.spec_from_file_location("reborn_resource_pack", Path(__file__).with_name("build-resource-pack.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def export_battle(disc, index):
    resources = {}
    for name, (offset, size) in sorted(index.items()):
        if not BATTLE.fullmatch(name) or read_at(disc, offset, 4) != b"EV\x03\0":
            continue
        _, messages = parse_battle(read_at(disc, offset, size))
        resources[name] = [
            {"message": message, "line": line, "source": chunk.decode("ascii"), "text": ""}
            for message, body in enumerate(messages)
            for line, chunk in enumerate(body.split(b"\n"))
            if editable_line(chunk)
        ]
    return {"version": 1, "battle": resources, "field": {}}


def field_message_table(data):
    """Find the MSG pointer table in the first PAC chunk's field event."""
    header, = struct.unpack_from("<I", data)
    event = 128 if header & 0x80000000 else 16
    chunk_size = header & 0xffffff
    if (header >> 24) & 0x7f != 8 or chunk_size < 32 or data[event:event + 2] != b"EV":
        return None
    size, = struct.unpack_from("<I", data, event + 4)
    if not 32 <= size <= chunk_size:
        raise ValueError("Invalid field event size.")
    first, first_offset, first_count = EV_SECTION.unpack_from(data, event + 8)
    if first != b"1st\x01" or not 1 <= first_count <= 64:
        return None
    descriptor = event + 8 + EV_SECTION.size + 4 * first_count
    tag, start, count = EV_SECTION.unpack_from(data, descriptor)
    if tag != b"MSG\x01" or count == 0:
        return None
    table = descriptor + EV_SECTION.size
    following = table + 4 * count
    if not 1 <= count <= 4096 or following + EV_SECTION.size > event + first_offset:
        raise ValueError("Invalid field message table.")
    next_tag, end, _ = EV_SECTION.unpack_from(data, following)
    if (not next_tag[:3].isalnum() or next_tag[3] != 1
            or not first_offset < start < end <= size or event + end > MAX_FIELD_TEXT):
        raise ValueError("Invalid field message extent.")
    offsets = struct.unpack_from(f"<{count}I", data, table)
    if offsets[0] != start or any(a >= b for a, b in zip(offsets, (*offsets[1:], end))):
        raise ValueError("Invalid field message offsets.")
    return tuple(event + offset for offset in offsets), event + end


def field_lines(data, offsets, end):
    if end > len(data):
        raise ValueError("Field message extent exceeds the decoded data.")
    entries = []
    for message, (start, stop) in enumerate(zip(offsets, (*offsets[1:], end))):
        body, separator, padding = data[start:stop].partition(b"\0")
        if not separator or any(padding):
            continue
        offset = start
        for line, chunk in enumerate(body.split(b"\n")):
            cursor = 0
            ranges = [(match.start(), match.end()) for match in FIELD_COMMAND.finditer(chunk)]
            for left, right in (*ranges, (len(chunk), len(chunk))):
                part = chunk[cursor:left]
                text = part.strip(b" ")
                if 1 <= len(text) <= 160 and editable_line(text) and FIELD_LETTER.search(text):
                    location = offset + cursor + len(part) - len(part.lstrip(b" "))
                    entries.append({"message": message, "line": line, "offset": location, "length": len(text),
                                    "source": text.decode("ascii"), "text": ""})
                cursor = right
            offset += len(chunk) + 1
    return entries


def export_field(disc, index, pattern):
    codec = load_field_codec()
    fields = {}
    skipped = 0
    for name, (offset, size) in sorted(index.items()):
        if not FIELD.fullmatch(name) or not fnmatch.fnmatchcase(name, pattern):
            continue
        try:
            original = read_at(disc, offset, size)
            data, _ = codec.lzss(original, prefix=64 * 1024)
            table = field_message_table(data)
            if table is None:
                skipped += 1
                continue
            offsets, end = table
            if end > len(data):
                data, _ = codec.lzss(original, prefix=end)
            entries = field_lines(data, offsets, end)
        except (ValueError, IndexError, struct.error):
            skipped += 1
            continue
        if entries:
            fields[name] = entries
        else:
            skipped += 1
    return fields, skipped


def boot_text_entries(elf):
    entries = {}
    for kind, table, count, stride, first, end in BOOT_TEXT_TABLES:
        for i in range(count):
            pointer, = struct.unpack_from("<I", elf, table + i * stride)
            offset = pointer - BOOT_FILE_TO_RAM
            if not first <= offset < end or offset % 8:
                continue
            stop = elf.find(b"\0", offset, min(end, offset + 161))
            if stop < 0:
                continue
            text = elf[offset:stop]
            if not editable_line(text):
                continue
            capacity = stop
            aligned = min((stop + 8) & ~7, end)
            while capacity + 1 < aligned and not elf[capacity + 1]:
                capacity += 1
            entries[offset] = {"kind": kind, "offset": offset, "length": capacity - offset,
                               "source": text.decode("ascii"), "text": ""}
    return dict(sorted(entries.items()))


def export_boot_text(disc):
    name = "SLUS_204.14"
    offset, size = root_extents(disc, {name})[name]
    return boot_text_entries(read_at(disc, offset, size))


def build_boot_text(entries, catalog):
    if not isinstance(catalog, dict) or type(catalog.get("version")) is not int or catalog["version"] != 1:
        raise ValueError("Unsupported language catalog version.")
    edits = catalog.get("boot_text")
    if not isinstance(edits, list) or any(not isinstance(edit, dict) for edit in edits):
        raise ValueError("Expected a boot_text list in the language catalog.")
    patches = {}
    for edit in edits:
        text = edit["text"]
        if text == "":
            continue
        offset = edit["offset"]
        if type(offset) is not int or offset not in entries or offset in patches:
            raise ValueError("Unknown or duplicate item or Arts text offset.")
        slot = entries[offset]
        if edit.get("source") != slot["source"] or not isinstance(text, str):
            raise ValueError(f"Boot text source does not match at offset {offset:#x}.")
        encoded = text.encode("ascii")
        if not editable_line(encoded) or len(encoded) > slot["length"]:
            raise ValueError(f"Boot text at {offset:#x} must be printable ASCII and fit {slot['length']} bytes.")
        patches[offset] = encoded
    if not patches or len(patches) > 1024:
        raise ValueError("Expected between 1 and 1024 translated boot text entries.")
    pack = bytearray(struct.pack("<8sI", BOOT_TEXT_MAGIC, len(patches)))
    for offset, text in sorted(patches.items()):
        pack.extend(struct.pack("<II", offset, len(text)))
        pack.extend(text)
    if len(pack) > 64 * 1024:
        raise ValueError("Boot text pack exceeds 64 KiB.")
    return pack, len(patches)


def read_catalog(path):
    with path.open("rb") as file:
        raw = file.read(MAX_CATALOG + 1)
    if len(raw) > MAX_CATALOG:
        raise ValueError("Language catalog exceeds 32 MiB.")
    return json.loads(raw)


def build(disc, index, catalog, output):
    if not isinstance(catalog, dict) or type(catalog.get("version")) is not int or catalog["version"] != 1:
        raise ValueError("Unsupported language catalog version.")
    replacements = []
    for group in ("battle", "field"):
        entries = catalog.get(group, {})
        if not isinstance(entries, dict):
            raise ValueError(f"{group} must be keyed by resource path.")
        pattern = BATTLE if group == "battle" else FIELD
        for name, changes in entries.items():
            if not pattern.fullmatch(name) or name not in index:
                raise ValueError(f"Unknown {group} resource: {name}")
            if not isinstance(changes, list) or any(not isinstance(change, dict) for change in changes):
                raise ValueError(f"Invalid translation entries for {name}.")
            changes = [change for change in changes if change.get("text") != ""]
            if not changes:
                continue
            offset, size = index[name]
            original = read_at(disc, offset, size)
            try:
                if group == "battle":
                    updated = rebuild_battle(original, changes)
                else:
                    codec = load_field_codec()
                    data, tokens = codec.lzss(original)
                    codec.translate_data(data, changes)
                    updated = codec.encode_lzss(original, data, tokens)
            except (ValueError, IndexError, KeyError, TypeError, struct.error) as error:
                raise ValueError(f"{name}: {error}") from error
            replacements.append((offset, updated))
    if not replacements:
        raise ValueError("The catalog has no translated text.")
    replacements.sort(key=lambda entry: entry[0])
    if any(a + len(data) > b for (a, data), (b, _) in zip(replacements, replacements[1:])):
        raise ValueError("Two translated resources overlap on disc.")
    with tempfile.TemporaryDirectory(prefix=".reborn-language-", dir=output.parent) as temp:
        prepared = Path(temp) / "language.iso"
        with prepared.open("xb") as target:
            disc.seek(0)
            shutil.copyfileobj(disc, target, 4 * 1024 * 1024)
            for offset, data in replacements:
                target.seek(offset)
                target.write(data)
        # A hard link publishes the finished image atomically without replacing any existing file.
        output.hardlink_to(prepared)
    return len(replacements)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    export = commands.add_parser("export-battle", help="export a local catalog of editable battle text")
    all_text = commands.add_parser("export", help="export supported battle, field, item and Arts text")
    all_text.add_argument("--field", default="data/field/*", help="glob limiting which field resources to scan")
    patch = commands.add_parser("build", help="build a new local ISO from battle and field entries")
    boot = commands.add_parser("build-boot-text", help="build an item and Arts text sidecar")
    for command in (export, all_text, patch, boot):
        command.add_argument("disc", type=Path)
        command.add_argument("catalog", type=Path)
    patch.add_argument("output", type=Path)
    boot.add_argument("output", type=Path)
    args = parser.parse_args()
    try:
        if args.command in ("build", "build-boot-text") and args.output.exists():
            raise ValueError("Choose a new output file.")
        with args.disc.open("rb") as disc:
            if hashlib.file_digest(disc, "sha256").hexdigest() != DISC_SHA256:
                raise ValueError("This tool requires the verified original US SLUS-20414 image.")
            if args.command == "build-boot-text":
                pack, count = build_boot_text(export_boot_text(disc), read_catalog(args.catalog))
                with tempfile.TemporaryDirectory(prefix=".reborn-language-", dir=args.output.parent) as temp:
                    prepared = Path(temp) / "language.rbt"
                    prepared.write_bytes(pack)
                    args.output.hardlink_to(prepared)
                print(f"Built {args.output} with {count} item and Arts text edits.")
                return
            index = archive_index(disc)
            if args.command in ("export", "export-battle"):
                catalog = export_battle(disc, index)
                if args.command == "export":
                    catalog["field"], skipped = export_field(disc, index, args.field)
                    catalog["boot_text"] = list(export_boot_text(disc).values())
                    count = sum(map(len, catalog["field"].values()))
                    print(f"Found {count} editable spans in {len(catalog['field'])} field archives; skipped {skipped}.")
                    print(f"Found {len(catalog['boot_text'])} editable item and Arts strings.")
                entries = sum(map(len, catalog["battle"].values()))
                with args.catalog.open("x", encoding="utf-8") as file:
                    json.dump(catalog, file, indent=2)
                    file.write("\n")
                print(f"Exported {entries} editable lines in {len(catalog['battle'])} battle archives.")
            else:
                count = build(disc, index, read_catalog(args.catalog), args.output)
                print(f"Built {args.output} with {count} translated resources.")
    except (OSError, ValueError, IndexError, KeyError, TypeError, struct.error) as error:
        parser.exit(1, f"Language mod: {error}\n")


if __name__ == "__main__":
    main()
