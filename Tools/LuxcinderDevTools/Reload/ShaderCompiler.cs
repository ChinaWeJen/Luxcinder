using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace LuxcinderDevTools.Reload;

internal static class ShaderCompiler
{
    internal static byte[] Compile(string root, string relative, string cache, byte[] template, string compilerPath = null)
    {
        root = Path.GetFullPath(root);
        cache = Path.GetFullPath(cache);
        string compiler = compilerPath ?? Path.Combine(root, "Tools", "fxc", "fxc.exe");
        if (!File.Exists(compiler)) throw new FileNotFoundException("Tools/fxc/fxc.exe is required for .fx hot reload.");
        bool noPreshaders = ReadNoPreshaders(Path.ChangeExtension(Path.Combine(root, relative), ".fxbuild.json"));
        Directory.CreateDirectory(cache);
        string output = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".fxo");
        try
        {
            var info = new ProcessStartInfo(compiler)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(Path.Combine(root, relative))! };
            foreach (string arg in new[] { "/T", "fx_2_0", "/nologo", "/Fo", output, Path.Combine(root, relative) })
                info.ArgumentList.Add(arg);
            if (noPreshaders) info.ArgumentList.Add("/Op");
            using var process = Process.Start(info) ?? throw new IOException("Could not start shader compiler.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(15000)) { process.Kill(true); throw new IOException("Shader compilation timed out."); }
            string log = stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
            if (process.ExitCode != 0) throw new InvalidDataException(log);
            return WrapEffect(template, File.ReadAllBytes(output));
        }
        finally { if (File.Exists(output)) File.Delete(output); }
    }

    internal static bool ReadNoPreshaders(string profilePath)
    {
        if (!File.Exists(profilePath)) return false;
        using var profile = JsonDocument.Parse(File.ReadAllText(profilePath).TrimStart('\uFEFF'));
        if (profile.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Shader build profile must be an object.");
        bool result = false;
        foreach (JsonProperty property in profile.RootElement.EnumerateObject())
        {
            if (property.Name != "NoPreshaders" || property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Shader build profile only supports boolean NoPreshaders.");
            result = property.Value.GetBoolean();
        }
        return result;
    }

    // Preserve the actual XNB reader table instead of assuming a fixed header length.
    internal static byte[] WrapEffect(byte[] template, byte[] bytecode)
    {
        using var input = new MemoryStream(template, false);
        using var reader = new BinaryReader(input, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(3)) != "XNB") throw new InvalidDataException("Invalid XNB template.");
        reader.ReadByte(); reader.ReadByte();
        if ((reader.ReadByte() & 0xC0) != 0) throw new InvalidDataException("An uncompressed Effect XNB template is required.");
        if (reader.ReadInt32() != template.Length) throw new InvalidDataException("Truncated XNB template.");
        int readers = reader.Read7BitEncodedInt();
        if (readers < 1 || readers > 32) throw new InvalidDataException("Invalid XNB reader table.");
        var names = new string[readers];
        for (int i = 0; i < readers; i++) { names[i] = reader.ReadString(); reader.ReadInt32(); }
        if (reader.Read7BitEncodedInt() != 0) throw new InvalidDataException("Shared XNB resources are unsupported.");
        int root = reader.Read7BitEncodedInt() - 1;
        if (root < 0 || root >= readers || !names[root].Contains("EffectReader", StringComparison.Ordinal))
            throw new InvalidDataException("The XNB template is not an Effect.");
        int sizeOffset = (int)input.Position;
        int oldSize = reader.ReadInt32();
        if (oldSize < 1 || input.Position + oldSize != template.Length) throw new InvalidDataException("Invalid effect payload.");
        using var output = new MemoryStream();
        output.Write(template, 0, (int)input.Position);
        output.Write(bytecode);
        byte[] result = output.ToArray();
        BitConverter.GetBytes(result.Length).CopyTo(result, 6);
        BitConverter.GetBytes(bytecode.Length).CopyTo(result, sizeOffset);
        return result;
    }
}
