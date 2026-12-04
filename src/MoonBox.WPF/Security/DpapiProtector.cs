using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace MoonBox.WPF.Security
{
    /// <summary>
    /// Encrypts settings values with Windows DPAPI, scoped to the current user, so secrets are never written to
    /// the settings file in plain text.
    /// </summary>
    /// <remarks>
    /// Calls crypt32 directly rather than using <c>System.Security.Cryptography.ProtectedData</c>. That type ships in
    /// its own assembly on modern .NET, and the plugin build script deletes every <c>System.*.dll</c> it copies into
    /// the LaunchBox plugin folder because LaunchBox supplies those assemblies itself. A shipped copy would therefore
    /// vanish and the plugin would fail at runtime.
    /// </remarks>
    internal static class DpapiProtector
    {
        /// <summary>
        /// Marks a value as encrypted. Values without it are legacy plain text and are still accepted, so existing
        /// settings keep working until the next save re-encrypts them.
        /// </summary>
        private const string CipherTextPrefix = "dpapi:";

        /// <summary>Prevents DPAPI from showing UI prompts, which would be inappropriate inside a plugin.</summary>
        private const int CryptProtectUiForbidden = 0x1;

        /// <summary>Encrypts a value for the current Windows user. Empty input yields an empty string.</summary>
        public static string Protect(string? plainText)
        {
            if (string.IsNullOrEmpty(plainText))
            {
                return string.Empty;
            }

            byte[] encrypted = Transform(Encoding.UTF8.GetBytes(plainText), encrypt: true);

            return CipherTextPrefix + Convert.ToBase64String(encrypted);
        }

        /// <summary>Whether a stored value has already been encrypted by <see cref="Protect"/>.</summary>
        public static bool IsProtected(string? value) =>
            !string.IsNullOrEmpty(value) && value.StartsWith(CipherTextPrefix, StringComparison.Ordinal);

        /// <summary>
        /// Decrypts a value previously produced by <see cref="Protect"/>. Returns an empty string when the value
        /// cannot be decrypted, which happens when it was written by a different Windows user.
        /// </summary>
        public static string Unprotect(string? cipherText)
        {
            if (string.IsNullOrEmpty(cipherText))
            {
                return string.Empty;
            }

            if (!cipherText.StartsWith(CipherTextPrefix, StringComparison.Ordinal))
            {
                // Saved before encryption was introduced; usable as-is until the next save encrypts it.
                return cipherText;
            }

            try
            {
                byte[] encrypted = Convert.FromBase64String(cipherText[CipherTextPrefix.Length..]);

                return Encoding.UTF8.GetString(Transform(encrypted, encrypt: false));
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException or Win32Exception)
            {
                // Fails closed so a wrong password is obvious rather than silently sending garbage to Sunshine.
                return string.Empty;
            }
        }

        private static byte[] Transform(byte[] data, bool encrypt)
        {
            GCHandle dataHandle = GCHandle.Alloc(data, GCHandleType.Pinned);

            try
            {
                var input = new DataBlob
                {
                    cbData = data.Length,
                    pbData = dataHandle.AddrOfPinnedObject(),
                };

                bool succeeded = encrypt
                    ? CryptProtectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out DataBlob output)
                    : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output);

                if (!succeeded)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                try
                {
                    byte[] result = new byte[output.cbData];
                    Marshal.Copy(output.pbData, result, 0, output.cbData);

                    return result;
                }
                finally
                {
                    // DPAPI allocates the output buffer; the caller owns it.
                    if (output.pbData != IntPtr.Zero)
                    {
                        LocalFree(output.pbData);
                    }
                }
            }
            finally
            {
                dataHandle.Free();
            }
        }

        [DllImport("crypt32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptProtectData(
            ref DataBlob dataIn,
            IntPtr description,
            IntPtr optionalEntropy,
            IntPtr reserved,
            IntPtr promptStruct,
            int flags,
            out DataBlob dataOut);

        [DllImport("crypt32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptUnprotectData(
            ref DataBlob dataIn,
            IntPtr description,
            IntPtr optionalEntropy,
            IntPtr reserved,
            IntPtr promptStruct,
            int flags,
            out DataBlob dataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;
        }
    }
}
