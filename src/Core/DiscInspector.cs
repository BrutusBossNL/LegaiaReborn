using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LegaiaReborn
{
    public sealed class DiscReport
    {
        public long ImageBytes;
        public string ImageSha256;
        public string BootFile;
        public string ElfSha256;
        public uint EntryPoint;
        public int ProgramHeaders;
        public bool HasSymbolTable;

        public override string ToString()
        {
            return "Image bytes: " + ImageBytes + "\r\nSHA-256: " + ImageSha256 +
                "\r\nBoot ELF: " + BootFile + "\r\nELF SHA-256: " + ElfSha256 +
                "\r\nEntry: 0x" + EntryPoint.ToString("X8") +
                "\r\nProgram headers: " + ProgramHeaders +
                "\r\nSymbol table: " + (HasSymbolTable ? "present" : "absent") +
                "\r\n\r\nInspection only. Game identity is not yet verified against a known hash.\r\n" +
                "Translation, runtime integration and gameplay validation are not implemented.";
        }
    }

    public static class DiscInspector
    {
        const int Sector = 2048;
        sealed class Record { public uint Lba; public uint Size; public byte Flags; }
        static uint U32(byte[] b, int p) { return BitConverter.ToUInt32(b, p); }
        static ushort U16(byte[] b, int p) { return BitConverter.ToUInt16(b, p); }
        static byte[] Read(Stream s, long offset, int count)
        {
            if (offset < 0 || count < 0 || offset > s.Length - count)
                throw new InvalidDataException("Image extent is outside the input.");
            s.Position = offset;
            byte[] data = new byte[count];
            int done = 0;
            while (done < count)
            {
                int n = s.Read(data, done, count - done);
                if (n == 0) throw new EndOfStreamException();
                done += n;
            }
            return data;
        }
        static Record ParseRecord(byte[] b, int p, int limit)
        {
            int n = b[p];
            if (n < 34 || p + n > limit || b[p + 32] > n - 33 || b[p + 1] != 0)
                throw new InvalidDataException("Invalid or extended ISO directory record.");
            uint lba = U32(b, p + 2), size = U32(b, p + 10);
            // ISO9660 stores both endian representations; require agreement.
            for (int i = 0; i < 4; i++)
                if (b[p + 2 + i] != b[p + 9 - i] || b[p + 10 + i] != b[p + 17 - i])
                    throw new InvalidDataException("Inconsistent ISO extent metadata.");
            if ((b[p + 25] & 0x80) != 0 || b[p + 26] != 0 || b[p + 27] != 0)
                throw new InvalidDataException("Multi-extent and interleaved files are unsupported.");
            return new Record { Lba = lba, Size = size, Flags = b[p + 25] };
        }
        static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        public static DiscReport Inspect(string path)
        {
            byte[] bootElf;
            return ReadImage(path, out bootElf);
        }

        static DiscReport ReadImage(string path, out byte[] bootElf)
        {
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                DiscReport report = InspectStream(input, out bootElf);
                input.Position = 0;
                using (var sha = SHA256.Create())
                    report.ImageSha256 = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                return report;
            }
        }

        public static DiscReport ExportBootElf(string path, string destination)
        {
            var outputDirectory = new DirectoryInfo(destination);
            var parent = outputDirectory.Parent;
            if (parent == null || !parent.Exists)
                throw new IOException("Choose a new output directory inside an existing directory.");
            string target = outputDirectory.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (var directory = parent; directory != null; directory = directory.Parent)
                if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Output may not pass through a directory link.");
            if (Directory.Exists(target) || File.Exists(target))
                throw new IOException("Output already exists. Choose a new directory.");

            byte[] bootElf;
            DiscReport report = ReadImage(path, out bootElf);
            string staging = Path.Combine(parent.FullName, ".ps2-input-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                string elfPath = Path.Combine(staging, "boot.elf");
                using (var output = new FileStream(elfPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(bootElf, 0, bootElf.Length);
                string manifest = string.Format(CultureInfo.InvariantCulture,
                    "{{\n  \"schemaVersion\": 1,\n  \"imageBytes\": {0},\n  \"imageSha256\": \"{1}\",\n" +
                    "  \"bootFile\": \"{2}\",\n  \"elfFile\": \"boot.elf\",\n  \"elfBytes\": {3},\n" +
                    "  \"elfSha256\": \"{4}\",\n  \"entryPoint\": {5}\n}}\n",
                    report.ImageBytes, report.ImageSha256, report.BootFile, bootElf.Length, report.ElfSha256, report.EntryPoint);
                File.WriteAllText(Path.Combine(staging, "input.json"), manifest, new UTF8Encoding(false));
                Directory.Move(staging, target);
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    File.Delete(Path.Combine(staging, "boot.elf"));
                    File.Delete(Path.Combine(staging, "input.json"));
                    Directory.Delete(staging);
                }
            }
            return report;
        }

        // Public for synthetic fixtures; does not execute or extract any game data.
        public static DiscReport InspectStream(Stream input)
        {
            byte[] bootElf;
            return InspectStream(input, out bootElf);
        }

        static DiscReport InspectStream(Stream input, out byte[] elf)
        {
            byte[] pvd = null;
            for (int i = 16; i < 80; i++)
            {
                byte[] d = Read(input, (long)i * Sector, Sector);
                if (Encoding.ASCII.GetString(d, 1, 5) != "CD001" || d[6] != 1)
                    throw new InvalidDataException("Expected a 2048-byte-sector ISO9660 image.");
                if (d[0] == 1) { pvd = d; break; }
                if (d[0] == 255) break;
            }
            if (pvd == null || U16(pvd, 128) != Sector || pvd[130] != 8 || pvd[131] != 0)
                throw new InvalidDataException("Missing primary volume or unsupported sector size.");
            Record root = ParseRecord(pvd, 156, Sector);
            if ((root.Flags & 2) == 0 || root.Size > 4 * 1024 * 1024)
                throw new InvalidDataException("Invalid or oversized root directory.");
            byte[] directory = Read(input, (long)root.Lba * Sector, (int)root.Size);
            var files = new Dictionary<string, Record>(StringComparer.OrdinalIgnoreCase);
            for (int p = 0; p < directory.Length; )
            {
                if (directory[p] == 0) { p = (p / Sector + 1) * Sector; continue; }
                Record record = ParseRecord(directory, p, Math.Min(directory.Length, (p / Sector + 1) * Sector));
                string name = Encoding.ASCII.GetString(directory, p + 33, directory[p + 32]);
                if (name != "\0" && name != "\x01")
                {
                    if (files.ContainsKey(name)) throw new InvalidDataException("Duplicate ISO filename.");
                    files.Add(name, record);
                }
                p += directory[p];
            }
            Record cnf;
            if (!files.TryGetValue("SYSTEM.CNF;1", out cnf) || (cnf.Flags & 2) != 0 || cnf.Size > 65536)
                throw new InvalidDataException("Missing or oversized SYSTEM.CNF.");
            string config = Encoding.ASCII.GetString(Read(input, (long)cnf.Lba * Sector, (int)cnf.Size));
            Match boot = Regex.Match(config, @"^\s*BOOT2\s*=\s*cdrom0:\\([A-Za-z0-9_.]+);1\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (!boot.Success) throw new InvalidDataException("Unsupported BOOT2 path (root files only).");
            string filename = boot.Groups[1].Value + ";1";
            Record executable;
            if (!files.TryGetValue(filename, out executable) || (executable.Flags & 2) != 0 || executable.Size > 64 * 1024 * 1024)
                throw new InvalidDataException("Missing or oversized boot ELF.");
            elf = Read(input, (long)executable.Lba * Sector, (int)executable.Size);
            if (elf.Length < 52 || elf[0] != 0x7f || elf[1] != 'E' || elf[2] != 'L' || elf[3] != 'F' ||
                elf[4] != 1 || elf[5] != 1 || elf[6] != 1 || U16(elf, 16) != 2 || U16(elf, 18) != 8 || U32(elf, 20) != 1 || U16(elf, 40) != 52)
                throw new InvalidDataException("Expected a little-endian ELF32 MIPS executable.");
            uint ph = U32(elf, 28), sh = U32(elf, 32);
            int phCount = U16(elf, 44), shCount = U16(elf, 48);
            if (phCount == 0 || U16(elf, 42) != 32 || (long)ph + phCount * 32L > elf.Length ||
                (shCount > 0 && (U16(elf, 46) != 40 || (long)sh + shCount * 40L > elf.Length)))
                throw new InvalidDataException("Invalid ELF header tables.");
            uint entry = U32(elf, 24);
            bool mappedEntry = false, symbols = false;
            for (int i = 0; i < phCount; i++)
            {
                int p = (int)ph + i * 32;
                if (U32(elf, p) != 1) continue;
                uint size = U32(elf, p + 16), memory = U32(elf, p + 20), address = U32(elf, p + 8);
                if ((long)U32(elf, p + 4) + size > elf.Length || size > memory || (ulong)address + memory > 0x100000000UL)
                    throw new InvalidDataException("Invalid ELF load segment.");
                if ((U32(elf, p + 24) & 1) != 0 && entry >= address && (ulong)entry < (ulong)address + memory)
                    mappedEntry = true;
            }
            if (!mappedEntry) throw new InvalidDataException("ELF entry is outside executable load segments.");
            for (int i = 0; i < shCount; i++)
            {
                int p = (int)sh + i * 40;
                if (U32(elf, p + 4) != 8 && (long)U32(elf, p + 16) + U32(elf, p + 20) > elf.Length)
                    throw new InvalidDataException("ELF section exceeds file bounds.");
                if (U32(elf, p + 4) == 2) symbols = true;
            }
            return new DiscReport { ImageBytes = input.Length, BootFile = filename, ElfSha256 = Hash(elf),
                EntryPoint = entry, ProgramHeaders = phCount, HasSymbolTable = symbols };
        }
    }
}
