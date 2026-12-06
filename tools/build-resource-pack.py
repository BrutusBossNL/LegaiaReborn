"""Build a local Reborn translation or model pack from a verified US disc."""

import argparse
import hashlib
import json
import os
import struct
import tempfile
from pathlib import Path


RESOURCES = {
    "translation": (641185792, 3051520, "3f2a0eba38baa350fa44053d4f53c4df2c9098b31e122c90b1f59c2f32a2d169"),
    "model": (190640128, 165888, "a5b81b8e3c94a9119a17243a9198fdcb42ef83f11265c84e4a625de8127c86f8"),
}
MAX_TRANSLATION_JSON = 1024 * 1024


def original_resource(disc, kind):
    offset, size, expected = RESOURCES[kind]
    with disc.open("rb") as file:
        file.seek(offset)
        original = file.read(size)
    if hashlib.sha256(original).hexdigest() != expected:
        raise ValueError(f"{kind} resource does not match the reviewed SLUS-20414 disc.")
    return original


def write_pack(path, disc, kind, original, replacement):
    if path.resolve() == disc.resolve():
        raise ValueError("The output must not overwrite the disc.")
    offset, size, _ = RESOURCES[kind]
    if len(replacement) != size:
        raise ValueError("Replacement must fit the original resource allocation.")
    fingerprint = 0xcbf29ce484222325
    for byte in original:
        fingerprint = ((fingerprint ^ byte) * 0x100000001b3) & 0xffffffffffffffff
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, temp = tempfile.mkstemp(dir=path.parent, prefix=".reborn-")
    try:
        with os.fdopen(fd, "wb") as file:
            file.write(struct.pack("<8sIIQ", b"LRBPACK1", offset, size, fingerprint))
            file.write(replacement)
        os.replace(temp, path)
    finally:
        Path(temp).unlink(missing_ok=True)


def lzss(source, *, prefix=None):
    """Read the single-file LZSS stream and retain the original token encoding."""
    size, = struct.unpack_from("<I", source)
    if not 0 < size <= 16 * 1024 * 1024:
        raise ValueError("Unsupported LZSS resource size.")
    if prefix is not None:
        size = min(size, prefix)
    offset = 4
    output = bytearray()
    tokens = []
    while len(output) < size:
        flags = source[offset]
        offset += 1
        for bit in range(8):
            if len(output) == size:
                break
            start = len(output)
            if flags & (1 << bit):
                output.append(source[offset])
                if prefix is None:
                    tokens.append((start, 1, start, offset))
                offset += 1
                continue
            low, high = source[offset:offset + 2]
            count = min((high & 15) + 3, size - start)
            ring = low | ((high & 240) << 4)
            match = start + ((ring - (start + 0xfee)) & 4095) - 4096
            if prefix is None:
                tokens.append((start, count, match, offset))
            for index in range(match, match + count):
                output.append(output[index] if index >= 0 else 0)
            offset += 2
    return output, tokens


def translate_data(data, entries):
    changes = []
    for entry in entries:
        location, length, translated = entry["offset"], entry["length"], entry["text"]
        if type(location) is not int or type(length) is not int or not 1 <= length <= 160:
            raise ValueError("Each message range has an integer offset and a length from 1 to 160.")
        if location < 0 or location + length > len(data):
            raise ValueError("Message is outside the resource.")
        translated = translated.encode("ascii")
        original = bytes(data[location:location + length])
        if (not translated or len(translated) > length or
                any(byte < 32 or byte > 126 or byte == 47 for byte in original + translated)):
            raise ValueError("Text must fit its original printable span and preserve control tokens.")
        if "source" in entry and entry["source"] != original.decode("ascii"):
            raise ValueError("Translation source does not match the extracted text.")
        changes.append((location, location + length, translated.ljust(length)))
    if not changes:
        raise ValueError("The pack needs at least one message.")
    changes.sort()
    if any(end > following for (_, end, _), (following, _, _) in zip(changes, changes[1:])):
        raise ValueError("Overlapping message entries.")
    for location, end, translated in changes:
        data[location:end] = translated


def encode_lzss(source, data, tokens):
    encoded = bytearray(struct.pack("<I", len(data)))
    group = []

    def push(literal, payload):
        group.append((literal, payload))
        if len(group) == 8:
            flush()

    def flush():
        if not group:
            return
        encoded.append(sum(literal << bit for bit, (literal, _) in enumerate(group)))
        for _, payload in group:
            encoded.extend(payload)
        group.clear()

    for start, count, match, offset in tokens:
        if count > 1 and all(data[start + i] == (data[match + i] if match + i >= 0 else 0) for i in range(count)):
            push(False, source[offset:offset + 2])
        else:
            for byte in data[start:start + count]:
                push(True, bytes((byte,)))
    flush()
    if len(encoded) > len(source):
        raise ValueError("The translated LZSS stream exceeds its original disc allocation.")
    if lzss(encoded)[0] != data:
        raise ValueError("LZSS round-trip check failed.")
    return encoded.ljust(len(source), b"\0")


def read_messages(path):
    with path.open("rb") as file:
        messages = file.read(MAX_TRANSLATION_JSON + 1)
    if len(messages) > MAX_TRANSLATION_JSON:
        raise ValueError("Translation catalog exceeds 1 MiB.")
    entries = json.loads(messages)
    if not isinstance(entries, list) or not 1 <= len(entries) <= 1024:
        raise ValueError("Expected 1 to 1024 translation entries.")
    return entries


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("disc", type=Path)
    parser.add_argument("messages", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    if args.messages.resolve() == args.output.resolve():
        raise ValueError("The translation catalog needs a separate output file.")
    entries = read_messages(args.messages)
    original = original_resource(args.disc, "translation")
    data, tokens = lzss(original)
    translate_data(data, entries)
    translated = encode_lzss(original, data, tokens)
    write_pack(args.output, args.disc, "translation", original, translated)
    print(f"Prepared {len(entries)} translated message ranges in {args.output}.")


if __name__ == "__main__":
    main()
