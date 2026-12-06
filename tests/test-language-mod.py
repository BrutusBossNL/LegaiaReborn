"""Synthetic regression tests for the EV language mod writer."""

import importlib.util
import struct
import tempfile
import unittest
from pathlib import Path


path = Path(__file__).resolve().parents[1] / "tools" / "build-language-mod.py"
spec = importlib.util.spec_from_file_location("language_mod", path)
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


def fixture(size=2048):
    messages = [b"One\nKeep /control", b"Next\n\x81\x49"]
    start = mod.EV_HEADER.size + 4 * len(messages) + 8
    data = bytearray(start)
    for index, message in enumerate(messages):
        struct.pack_into("<I", data, mod.EV_HEADER.size + 4 * index, len(data))
        data.extend(message + b"\0")
    data.extend(b"\0" * (-len(data) % 4))
    mod.EV_HEADER.pack_into(data, 0, b"EV\x03\0", len(data), b"1st\x01", start, 0, b"MSG\x01", start, len(messages))
    struct.pack_into("<4sI", data, start - 8, b"___\0", len(data))
    return data.ljust(size, b"\0")


class LanguageModTests(unittest.TestCase):
    def test_build_boot_text_uses_only_catalogued_strings(self):
        offset = 0x37e168
        entry = {"offset": offset, "length": 15, "source": "Example", "text": "Test name"}
        catalog = {"version": 1, "boot_text": [entry]}
        pack, count = mod.build_boot_text({offset: entry}, catalog)
        self.assertEqual(count, 1)
        self.assertEqual(pack, struct.pack("<8sIII", b"LRBTEXT1", 1, offset, 9) + b"Test name")
        for mutation in ({"offset": offset + 1}, {"source": "Different"}, {"text": "Z" * 16}):
            change = dict(entry, **mutation)
            with self.subTest(change=change), self.assertRaises(ValueError):
                mod.build_boot_text({offset: entry}, {"version": 1, "boot_text": [change]})

    def test_extracts_only_bounded_field_spans_and_keeps_commands(self):
        body = b"Near /p0/ next\nline\0"
        unknown = b"A line\0extended"
        last = b"Safe\0"
        event = 128
        start = 72
        end = start + len(body + unknown + last)
        field = bytearray(event + end)
        struct.pack_into("<I", field, 0, 0x88000000 | end)
        struct.pack_into("<4sI", field, event, b"EV\x1b\0", end)
        mod.EV_SECTION.pack_into(field, event + 8, b"1st\x01", start - 8, 1)
        mod.EV_SECTION.pack_into(field, event + 24, b"MSG\x01", start, 3)
        struct.pack_into("<3I", field, event + 36, start, start + len(body), start + len(body + unknown))
        mod.EV_SECTION.pack_into(field, event + 48, b"EID\x01", end, 0)
        field[event + start:] = body + unknown + last
        offsets, bound = mod.field_message_table(field)
        spans = mod.field_lines(field, offsets, bound)
        self.assertEqual([span["source"] for span in spans], ["Near", "next", "line", "Safe"])
        self.assertEqual([span["message"] for span in spans], [0, 0, 0, 2])
        for span in spans:
            at = span["offset"]
            self.assertEqual(field[at:at + span["length"]], span["source"].encode("ascii"))

    def test_growth_updates_following_offsets_and_preserves_controls(self):
        original = fixture()
        replacement = "An entirely new line"
        result = mod.rebuild_battle(original, [{"message": 0, "line": 0, "text": replacement}])
        self.assertEqual(len(result), len(original))
        self.assertEqual(mod.parse_battle(result)[1], [replacement.encode() + b"\nKeep /control", b"Next\n\x81\x49"])
        self.assertGreater(struct.unpack_from("<I", result, 36)[0], struct.unpack_from("<I", original, 36)[0])

    def test_rejects_control_edits_and_archive_growth(self):
        for edit in [
            {"message": 0, "line": 1, "text": "No"},
            {"message": 1, "line": 1, "text": "No"},
            {"message": 0, "line": 0, "text": "Bad\\token"},
            {"message": 0, "line": 0, "text": "Two\nlines"},
        ]:
            with self.subTest(edit=edit), self.assertRaises(ValueError):
                mod.rebuild_battle(fixture(), [edit])
        with self.assertRaisesRegex(ValueError, "allocation"):
            mod.rebuild_battle(fixture(0), [{"message": 0, "line": 0, "text": "A longer first message"}])

    def test_build_writes_only_the_selected_range_and_keeps_existing_files(self):
        name = "data/battle/test.dat"
        catalog = {"version": 1, "battle": {name: [{"message": 0, "line": 0, "text": "New"}]}}
        source = b"before" + fixture() + b"after"
        with tempfile.TemporaryDirectory() as temporary:
            base, output = (Path(temporary) / name for name in ("source.iso", "language.iso"))
            base.write_bytes(source)
            index = {name: (len(b"before"), len(fixture()))}
            with base.open("rb") as disc:
                self.assertEqual(mod.build(disc, index, catalog, output), 1)
                result = output.read_bytes()
                self.assertEqual(result[:6] + result[-5:], b"beforeafter")
                with self.assertRaises(FileExistsError):
                    mod.build(disc, index, catalog, output)
            self.assertEqual(base.read_bytes(), source)
            self.assertEqual(output.read_bytes(), result)

    def test_build_field_span_reuses_the_existing_codec(self):
        name = "data/field/test.lzs"
        resource = (struct.pack("<IB", 8, 255) + b"Hi/Code!").ljust(2048, b"\0")
        catalog = {"version": 1, "field": {name: [{"offset": 0, "length": 2, "text": "OK"}]}}
        with tempfile.TemporaryDirectory() as temporary:
            base, output = (Path(temporary) / name for name in ("source.iso", "language.iso"))
            base.write_bytes(resource)
            with base.open("rb") as disc:
                self.assertEqual(mod.build(disc, {name: (0, len(resource))}, catalog, output), 1)
            self.assertEqual(len(output.read_bytes()), len(resource))
            self.assertEqual(mod.load_field_codec().lzss(output.read_bytes())[0], b"OK/Code!")

    def test_field_prefix_decode_matches_full_output(self):
        resource = struct.pack("<IB", 8, 255) + b"Hi/Code!"
        codec = mod.load_field_codec()
        self.assertEqual(codec.lzss(resource, prefix=5), (b"Hi/Co", []))
        self.assertEqual(codec.lzss(resource)[0], b"Hi/Code!")


if __name__ == "__main__":
    unittest.main()
