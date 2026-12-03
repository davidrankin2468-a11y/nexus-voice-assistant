using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class Updates
{
    private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromMinutes(2), MaxResponseContentBufferSize = 32 * 1024 * 1024 };
    private const string Feed = "https://nexus-voice-assistant.vercel.app/";

    public sealed class Envelope
    {
        public string manifest { get; set; }
        public string signature { get; set; }
    }

    public sealed class Manifest
    {
        public string version { get; set; }
        public string sha256 { get; set; }
    }

    internal static async Task<bool> TryInstallAsync(string appData, Func<bool> isIdle)
    {
        var keyPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "release-public.xml");
        if (!File.Exists(keyPath)) return false;
        var json = new JavaScriptSerializer();
        var envelope = json.Deserialize<Envelope>(await Client.GetStringAsync(Feed + "update.json"));
        var manifestBytes = Convert.FromBase64String(envelope.manifest);
        using (var key = new RSACryptoServiceProvider())
        {
            key.PersistKeyInCsp = false;
            key.FromXmlString(File.ReadAllText(keyPath));
            if (!key.VerifyData(manifestBytes, CryptoConfig.MapNameToOID("SHA256"),
                    Convert.FromBase64String(envelope.signature))) return false;
        }

        var manifest = json.Deserialize<Manifest>(System.Text.Encoding.UTF8.GetString(manifestBytes));
        if (!Version.TryParse(manifest.version, out var version) ||
            version.Revision != 0 || version <= Assembly.GetExecutingAssembly().GetName().Version ||
            manifest.sha256 == null || manifest.sha256.Length != 64) return false;

        var filename = "NexusVoiceSetup.exe";
        var tag = $"v{version.Major}.{version.Minor}.{version.Build}";
        var installer = await Client.GetByteArrayAsync(Feed + "downloads/" + tag + "/" + filename);
        using (var hash = SHA256.Create())
        {
            var actual = BitConverter.ToString(hash.ComputeHash(installer)).Replace("-", "");
            if (!actual.Equals(manifest.sha256, StringComparison.OrdinalIgnoreCase)) return false;
        }

        if (!isIdle()) return false;
        var folder = Path.Combine(appData, "updates", tag);
        Directory.CreateDirectory(folder);
        var installerPath = Path.Combine(folder, filename);
        File.WriteAllBytes(installerPath, installer);
        using (var process = Process.Start(new ProcessStartInfo(installerPath,
            "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-") { UseShellExecute = false }))
        {
            return process != null;
        }
    }
}
