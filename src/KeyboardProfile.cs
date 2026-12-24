using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace JiGe {
    // A shared VID/PID does not identify the retail keyboard. Save confirmation on this PC only.
    internal static class KeyboardProfile {
        static readonly string Profile=Path.Combine(ApplicationPaths.DataDirectory,"rainy75.receiver");
        static string Fingerprint(Port port) {
            using(var sha=SHA256.Create()) {
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(port.Path.ToUpperInvariant())));
            }
        }
        internal static bool IsRainy75(Port port) {
            if (port==null || port.Id!=Battery.Keyboard) return false;
            try { return File.ReadAllText(Profile).Trim()==Fingerprint(port); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        internal static bool ConfirmRainy75(Port port) {
            if (port==null || port.Id!=Battery.Keyboard) return false;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Profile));
                File.WriteAllText(Profile,Fingerprint(port));
                return true;
            } catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
