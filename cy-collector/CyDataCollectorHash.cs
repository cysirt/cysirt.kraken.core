using System.Security.Cryptography;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorHash
    {
        /// <returns>Null if the file does not exist or the collection failed.</returns>
        public static ICyDataHash? Collect(string fileName)
        {
            if (File.Exists(fileName))
            {
                try
                {
                    {
                        using var fileStream = CyFileForensic.OpenRead(fileName);

                        using HashAlgorithm md5 = MD5.Create();
                        using HashAlgorithm sha1 = SHA1.Create();
                        using HashAlgorithm sha256 = SHA256.Create();
                        using HashAlgorithm sha512 = SHA512.Create();

                        HashAlgorithm[] hashAlgorithms = [md5, sha1, sha256, sha512];

                        foreach (HashAlgorithm hash in hashAlgorithms)
                        {
                            hash.Initialize();
                        }

                        int read = 0;

                        var buffer = new byte[4096];

                        var entropyShannon = new CyEntropyShannon();
                        var cancellation = CyCancellation.Token;

                        while ((read = fileStream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            // Large files take seconds
                            cancellation.ThrowIfCancellationRequested();

                            foreach (HashAlgorithm hash in hashAlgorithms)
                            {
                                hash.TransformBlock(buffer, 0, read, buffer, 0);
                            }

                            entropyShannon.TransformBlock(buffer.AsSpan(0, read));
                        }

                        foreach (HashAlgorithm hash in hashAlgorithms)
                        {
                            hash.TransformFinalBlock(buffer, 0, 0);
                        }

                        var resultData = new CyDataHash
                        {
                            Md5 = md5.Hash != null ? BitConverter.ToString(md5.Hash).Replace("-", string.Empty).ToLower() : null,
                            Sha1 = sha1.Hash != null ? BitConverter.ToString(sha1.Hash).Replace("-", string.Empty).ToLower() : null,
                            Sha256 = sha256.Hash != null ? BitConverter.ToString(sha256.Hash).Replace("-", string.Empty).ToLower() : null,
                            Sha512 = sha512.Hash != null ? BitConverter.ToString(sha512.Hash).Replace("-", string.Empty).ToLower() : null,
                            EntropyShannon = entropyShannon.GetEntropy()
                        };

                        return resultData;
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of hash data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
            else
            {
                CyLog.Warning($"File \"{fileName}\" does not exist");
            }

            return null;
        }
    }
}
