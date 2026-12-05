using System;
using System.IO;
using System.Text;
using LegaiaReborn;

static class DiscInspectorTests
{
    static void W16(byte[] b, int p, ushort v) { Array.Copy(BitConverter.GetBytes(v), 0, b, p, 2); }
    static void W32(byte[] b, int p, uint v) { Array.Copy(BitConverter.GetBytes(v), 0, b, p, 4); }
    static void Both32(byte[] b, int p, uint v)
    {
        W32(b, p, v);
        byte[] big = BitConverter.GetBytes(v); Array.Reverse(big); Array.Copy(big, 0, b, p + 4, 4);
    }
    static int Record(byte[] b, int p, string name, uint lba, uint size, byte flags)
    {
        int n = 33 + name.Length; if (n % 2 != 0) n++;
        b[p] = (byte)n; Both32(b, p + 2, lba); Both32(b, p + 10, size);
        b[p + 25] = flags; b[p + 32] = (byte)name.Length;
        Encoding.ASCII.GetBytes(name).CopyTo(b, p + 33); return n;
    }
    static byte[] Fixture()
    {
        byte[] b = new byte[24 * 2048]; int p = 16 * 2048;
        b[p] = 1; Encoding.ASCII.GetBytes("CD001").CopyTo(b, p + 1); b[p + 6] = 1;
        W16(b, p + 128, 2048); b[p + 130] = 8;
        Record(b, p + 156, "\0", 20, 2048, 2);
        p = 20 * 2048;
        p += Record(b, p, "SYSTEM.CNF;1", 21, 37, 0);
        Record(b, p, "TEST_000.00;1", 22, 256, 0);
        Encoding.ASCII.GetBytes("BOOT2 = cdrom0:\\TEST_000.00;1\r\n").CopyTo(b, 21 * 2048);
        p = 22 * 2048;
        b[p] = 0x7f; b[p + 1] = (byte)'E'; b[p + 2] = (byte)'L'; b[p + 3] = (byte)'F';
        b[p + 4] = b[p + 5] = b[p + 6] = 1;
        W16(b, p + 16, 2); W16(b, p + 18, 8); W32(b, p + 20, 1);
        W32(b, p + 24, 0x100000); W32(b, p + 28, 52);
        W16(b, p + 40, 52); W16(b, p + 42, 32); W16(b, p + 44, 1);
        W32(b, p + 52, 1); W32(b, p + 60, 0x100000);
        W32(b, p + 68, 256); W32(b, p + 72, 256); W32(b, p + 76, 5);
        return b;
    }
    static void Reject(string name, Action<byte[]> mutate)
    {
        byte[] b = Fixture(); mutate(b);
        try { DiscInspector.InspectStream(new MemoryStream(b)); }
        catch (InvalidDataException) { Console.WriteLine("PASS " + name); return; }
        catch (EndOfStreamException) { Console.WriteLine("PASS " + name); return; }
        throw new Exception("Accepted malformed fixture: " + name);
    }
    static int Main(string[] args)
    {
        if (args.Length != 0 || Path.GetFileName(Environment.GetCommandLineArgs()[0]) == "Legaia2.exe")
            return GraphicsProfileTests.CaptureLaunch();
        try
        {
            var report = DiscInspector.InspectStream(new MemoryStream(Fixture()));
            if (report.BootFile != "TEST_000.00;1" || report.EntryPoint != 0x100000 || report.HasSymbolTable)
                throw new Exception("Incorrect valid fixture report.");
            Console.WriteLine("PASS valid synthetic ISO / ELF");
            Reject("invalid ISO magic", b => b[16 * 2048 + 1] = 0);
            Reject("truncated image", b => Both32(b, 16 * 2048 + 156 + 2, 1000));
            Reject("oversized directory", b => Both32(b, 16 * 2048 + 156 + 10, uint.MaxValue));
            Reject("directory record crossing boundary", b => b[20 * 2048] = 255);
            Reject("inconsistent endian extent", b => b[20 * 2048 + 6] = 1);
            Reject("multi-extent file", b => b[20 * 2048 + 25] = 128);
            Reject("BOOT2 traversal", b => Encoding.ASCII.GetBytes("BOOT2 = cdrom0:\\../BAD;1\r\n").CopyTo(b, 21 * 2048));
            Reject("non MIPS ELF", b => b[22 * 2048 + 18] = 3);
            Reject("program table outside ELF", b => W32(b, 22 * 2048 + 28, uint.MaxValue));
            Reject("load segment outside ELF", b => W32(b, 22 * 2048 + 56, uint.MaxValue));
            Reject("unmapped entry", b => W32(b, 22 * 2048 + 24, 0x200000));
            Reject("section table outside ELF", b => { W32(b, 22 * 2048 + 32, uint.MaxValue); W16(b, 22 * 2048 + 48, 1); });
            Console.WriteLine("13 synthetic disc checks passed.");
            CheckBootExport();
            BuildMonitorTests.Run();
            GraphicsProfileTests.Run();
            BuildInstallationTests.Run();
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    static void CheckBootExport()
    {
        string root = Path.Combine(Path.GetTempPath(), "ps2-export-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string iso = Path.Combine(root, "fixture.iso");
        string target = Path.Combine(root, "result");
        try
        {
            byte[] disc = Fixture();
            File.WriteAllBytes(iso, disc);
            var report = DiscInspector.ExportBootElf(iso, target);
            byte[] expected = new byte[256];
            Array.Copy(disc, 22 * 2048, expected, 0, expected.Length);
            string elf = Path.Combine(target, "boot.elf");
            string manifest = File.ReadAllText(Path.Combine(target, "input.json"));
            if (Convert.ToBase64String(File.ReadAllBytes(elf)) != Convert.ToBase64String(expected) ||
                !manifest.Contains(report.ImageSha256) || !manifest.Contains(report.ElfSha256) ||
                !manifest.Contains("\"elfBytes\": 256"))
                throw new Exception("Export bytes or manifest do not match the fixture.");
            ExpectExportFailure(iso, target);
            disc[22 * 2048] = 0;
            File.WriteAllBytes(iso, disc);
            string invalidTarget = Path.Combine(root, "invalid");
            ExpectExportFailure(iso, invalidTarget);
            if (Directory.Exists(invalidTarget) || Directory.GetDirectories(root, ".ps2-input-*").Length != 0)
                throw new Exception("Failed exports left output behind.");
            Console.WriteLine("PASS boot export bytes, manifest, no overwrite and failure cleanup");
        }
        finally
        {
            File.Delete(Path.Combine(target, "boot.elf"));
            File.Delete(Path.Combine(target, "input.json"));
            if (Directory.Exists(target)) Directory.Delete(target);
            File.Delete(iso);
            Directory.Delete(root);
        }
    }

    static void ExpectExportFailure(string iso, string target)
    {
        try { DiscInspector.ExportBootElf(iso, target); }
        catch (InvalidDataException) { return; }
        catch (IOException) { return; }
        throw new Exception("Export accepted input or output that should have been rejected.");
    }
}
