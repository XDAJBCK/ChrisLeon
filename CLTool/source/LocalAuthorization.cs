using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace DMUScale;

internal sealed class LocalAuthorization
{
    private readonly string path;
    private static readonly byte[] Salt = Convert.FromHexString("e8254eada007f8daebb3e2d0c1be530a");
    private static readonly byte[] Verifier = Convert.FromHexString("d0ee23b33b325d410c2956dbb7a6bdc0520332dd1c6a66e5548bfa197a88fdf4");

    internal LocalAuthorization(string directory) => path = Path.Combine(directory, "authorization-v1.dat");

    private static bool Matches(byte[] key) => key.Length == 32 &&
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(key), Verifier);

    internal bool IsRemembered()
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length is <= 0 or > 8192) return false;
            var blob = new byte[(int)stream.Length];
            stream.ReadExactly(blob);
            var key = Transform(blob, false);
            try { return Matches(key); }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        { return false; }
    }

    internal string Unlock(string password)
    {
        var key = Rfc2898DeriveBytes.Pbkdf2(password, Salt, 600000, HashAlgorithmName.SHA256, 32);
        try
        {
            if (!Matches(key)) return "密碼錯誤，請再試一次。";
            var blob = Transform(key, true);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(blob);
                    file.Flush(true);
                }
                File.Move(temporary, path, true);
            }
            finally { File.Delete(temporary); }
            return "";
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { internal int Size; internal IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, uint flags, out Blob output);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, uint flags, out Blob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    // DPAPI current-user scope. Flag 1 suppresses operating-system prompts.
    private static unsafe byte[] Transform(byte[] data, bool protect)
    {
        fixed (byte* pointer = data)
        {
            var input = new Blob { Size = data.Length, Data = (IntPtr)pointer };
            Blob output;
            bool ok = protect
                ? CryptProtectData(ref input, 0, 0, 0, 0, 1, out output)
                : CryptUnprotectData(ref input, 0, 0, 0, 0, 1, out output);
            if (!ok) throw new CryptographicException(Marshal.GetLastWin32Error());
            try
            {
                var result = new byte[output.Size];
                Marshal.Copy(output.Data, result, 0, output.Size);
                return result;
            }
            finally
            {
                if (!protect) CryptographicOperations.ZeroMemory(new Span<byte>((void*)output.Data, output.Size));
                LocalFree(output.Data);
            }
        }
    }
}
