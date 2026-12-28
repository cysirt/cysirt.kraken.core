using System.Formats.Asn1;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32.SafeHandles;
using PeNet;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.WinTrust;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Embedded Authenticode signatures, read through an open file handle so the last access time is not updated.
    /// Verification as AuthenticodeExaminer, with offline revocation checking.
    /// </summary>
    internal static class CyDataCollectorAuthenticodeSignature
    {
        // SPC_SP_OPUS_INFO_OBJID: program name and URL of the publisher
        private const string OpusInfoOid = "1.3.6.1.4.1.311.2.1.12";

        // szOID_NESTED_SIGNATURE, e.g. a SHA-256 signature next to a SHA-1 signature
        private const string NestedSignatureOid = "1.3.6.1.4.1.311.2.4.1";

        // szOID_RFC3161_counterSign
        private const string Rfc3161TimestampOid = "1.3.6.1.4.1.311.3.3.1";

        // Of an Authenticode timestamp (counter signature)
        private const string SigningTimeOid = "1.2.840.113549.1.9.5";

        // id-ct-TSTInfo
        private const string TstInfoOid = "1.2.840.113549.1.9.16.1.4";

        /// <summary>Time and signing certificate of the timestamp authority.</summary>
        public sealed record Timestamp(DateTimeOffset? Time, X509Certificate2? Certificate);

        public sealed record Signature(X509Certificate2? Certificate, string? PublisherDescription, string? PublisherUrl, bool HasPublisher, IReadOnlyList<Timestamp> Timestamps);

        /// <summary>
        /// Verifies the embedded signature through the file handle (see <see cref="CyFileForensic.OpenRead"/>).
        /// </summary>
        /// <returns>The validation result (see <see cref="GetState"/>).</returns>
        public static unsafe string Verify(SafeFileHandle file, string fileName)
        {
            fixed (char* fileNamePtr = fileName)
            {
                var fileInfo = new WINTRUST_FILE_INFO
                {
                    cbStruct = (uint)sizeof(WINTRUST_FILE_INFO),
                    pcwszFilePath = fileNamePtr,

                    // Read through this handle, not by path
                    hFile = new HANDLE(file.DangerousGetHandle())
                };

                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)sizeof(WINTRUST_DATA),
                    dwUIChoice = WINTRUST_DATA_UICHOICE.WTD_UI_NONE,
                    dwUnionChoice = WINTRUST_DATA_UNION_CHOICE.WTD_CHOICE_FILE,
                    dwStateAction = WINTRUST_DATA_STATE_ACTION.WTD_STATEACTION_IGNORE,

                    // Revocation lists only from the cache: the collection must not contact the internet
                    fdwRevocationChecks = WINTRUST_DATA_REVOCATION_CHECKS.WTD_REVOKE_WHOLECHAIN,
                    dwProvFlags = WINTRUST_DATA_PROVIDER_FLAGS.WTD_REVOCATION_CHECK_CHAIN | WINTRUST_DATA_PROVIDER_FLAGS.WTD_CACHE_ONLY_URL_RETRIEVAL
                };

                data.Anonymous.pFile = &fileInfo;

                var action = PInvoke.WINTRUST_ACTION_GENERIC_VERIFY_V2;

                // INVALID_HANDLE_VALUE: no interactive user
                return GetState(PInvoke.WinVerifyTrust(new HWND((nint)(-1)), ref action, &data));
            }
        }

        /// <summary>
        /// Result of WinVerifyTrust in the terms of AuthenticodeExaminer.SignatureCheckResult, others as "Invalid (0x...)".
        /// </summary>
        public static string GetState(int result)
        {
            return unchecked((uint)result) switch
            {
                0 => "Valid",
                0x80096010 => "BadDigest",
                0x800B0001 => "UnknownProvider",
                0x800B0003 => "UnknownSubject",
                0x800B0100 => "NoSignature",
                0x800B0101 => "CertificateExpired",
                0x800B0109 => "UntrustedRoot",
                0x800B010B => "UnknownFailure",
                0x800B010C => "RevokedCertificate",
                0x800B0111 => "ExplicitDistrust",
                var code => $"Invalid (0x{code:X8})"
            };
        }

        /// <summary>
        /// Reads the PKCS #7 signed data from the certificate table, null without embedded signature.
        /// </summary>
        public static byte[]? ReadEmbeddedSignature(Stream file)
        {
            if (!PeFile.TryParse(file, out var peFile) || peFile?.WinCertificate is not { } certificate)
            {
                return null;
            }

            return certificate.WCertificateType == PeNet.Header.Pe.WinCertificateType.PkcsSignedData ? certificate.BCertificate.ToArray() : null;
        }

        /// <summary>
        /// Gets every signer of PKCS #7 signed data, followed by its nested signatures.
        /// </summary>
        /// <exception cref="CryptographicException">The data is no valid signed data.</exception>
        public static IReadOnlyList<Signature> GetSignatures(ReadOnlySpan<byte> signedData)
        {
            var result = new List<Signature>();

            AddSignatures(signedData, result);

            return result;
        }

        private static void AddSignatures(ReadOnlySpan<byte> signedData, List<Signature> result)
        {
            var signedCms = new SignedCms();

            // The certificate table pads the signed data to 8 bytes
            AsnDecoder.ReadEncodedValue(signedData, AsnEncodingRules.BER, out _, out _, out var length);

            signedCms.Decode(signedData[..length]);

            foreach (var signer in signedCms.SignerInfos)
            {
                var (description, url, hasPublisher) = GetPublisher(signer);

                result.Add(new Signature(signer.Certificate, description, url, hasPublisher, GetTimestamps(signer)));

                foreach (var attribute in signer.UnsignedAttributes)
                {
                    if (attribute.Oid.Value != NestedSignatureOid)
                    {
                        continue;
                    }

                    foreach (var value in attribute.Values)
                    {
                        AddSignatures(value.RawData, result);
                    }
                }
            }
        }

        // Authenticode timestamps (counter signatures) and RFC 3161 timestamp tokens
        private static List<Timestamp> GetTimestamps(SignerInfo signer)
        {
            var timestamps = new List<Timestamp>();

            foreach (var counterSigner in signer.CounterSignerInfos)
            {
                timestamps.Add(new Timestamp(GetSigningTime(counterSigner), counterSigner.Certificate));
            }

            foreach (var attribute in signer.UnsignedAttributes)
            {
                if (attribute.Oid.Value != Rfc3161TimestampOid)
                {
                    continue;
                }

                foreach (var value in attribute.Values)
                {
                    // Not with Rfc3161TimestampToken.TryDecode: it rejects tokens of older timestamp servers that Windows accepts
                    try
                    {
                        var token = new SignedCms();

                        token.Decode(value.RawData);

                        if (token.ContentInfo.ContentType.Value == TstInfoOid)
                        {
                            timestamps.Add(new Timestamp(GetTimestampTime(token.ContentInfo.Content), token.SignerInfos.Count > 0 ? token.SignerInfos[0].Certificate : null));
                        }
                    }
                    catch (CryptographicException)
                    {
                        // The signature is collected without it
                    }
                }
            }

            return timestamps;
        }

        // Parsed from the text of genTime: decoding it as GeneralizedTime can be one tick off (".565" as ".5649999")
        private static DateTimeOffset? GetTimestampTime(byte[] tstInfoData)
        {
            try
            {
                // TSTInfo: version, policy, messageImprint, serialNumber, genTime, ...
                var tstInfo = new AsnReader(tstInfoData, AsnEncodingRules.BER).ReadSequence();

                tstInfo.ReadInteger();
                tstInfo.ReadObjectIdentifier();
                tstInfo.ReadSequence();
                tstInfo.ReadInteger();

                var genTime = tstInfo.ReadEncodedValue().Span;

                AsnDecoder.ReadEncodedValue(genTime, AsnEncodingRules.BER, out var contentOffset, out var contentLength, out _);

                var text = Encoding.ASCII.GetString(genTime.Slice(contentOffset, contentLength));

                if (DateTime.TryParseExact(text, ["yyyyMMddHHmmss'Z'", "yyyyMMddHHmmss.FFFFFFF'Z'"], CultureInfo.InvariantCulture,
                                           DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time))
                {
                    return new DateTimeOffset(time, TimeSpan.Zero);
                }

                return AsnDecoder.ReadGeneralizedTime(genTime, AsnEncodingRules.BER, out _);
            }
            catch (Exception e) when (e is AsnContentException or CryptographicException)
            {
                return null;
            }
        }

        private static DateTimeOffset? GetSigningTime(SignerInfo counterSigner)
        {
            foreach (var attribute in counterSigner.SignedAttributes)
            {
                if (attribute.Oid.Value == SigningTimeOid && attribute.Values.Count > 0)
                {
                    return new DateTimeOffset(new Pkcs9SigningTime(attribute.Values[0].RawData).SigningTime.ToUniversalTime());
                }
            }

            return null;
        }

        // SpcSpOpusInfo: [0] SpcString program name, [1] SpcLink URL or file
        private static (string? Description, string? Url, bool HasPublisher) GetPublisher(SignerInfo signer)
        {
            foreach (var attribute in signer.SignedAttributes)
            {
                if (attribute.Oid.Value != OpusInfoOid || attribute.Values.Count == 0)
                {
                    continue;
                }

                try
                {
                    var opusInfo = new AsnReader(attribute.Values[0].RawData, AsnEncodingRules.BER).ReadSequence();

                    string? description = null;
                    string? url = null;
                    string? file = null;

                    while (opusInfo.HasData)
                    {
                        var tag = opusInfo.PeekTag();

                        if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 0)))
                        {
                            description = ReadSpcString(opusInfo.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, true)));
                        }
                        else if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 1)))
                        {
                            (url, file) = ReadSpcLink(opusInfo.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 1, true)));
                        }
                        else
                        {
                            opusInfo.ReadEncodedValue();
                        }
                    }

                    // Like AuthenticodeExaminer: up to a null character, trimmed
                    description = Normalize(description);
                    url = Normalize(url);
                    file = Normalize(file);

                    return (description, url, !string.IsNullOrWhiteSpace(description) || !string.IsNullOrWhiteSpace(url) || !string.IsNullOrWhiteSpace(file));
                }
                catch (Exception e) when (e is AsnContentException or CryptographicException)
                {
                    // The signature is collected without it
                }
            }

            return (null, null, false);
        }

        private static string? Normalize(string? value) => value?.Split('\0')[0].Trim();

        // SpcString: [0] IMPLICIT BMPString or [1] IMPLICIT IA5String
        private static string? ReadSpcString(AsnReader reader)
        {
            var tag = reader.PeekTag();

            if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 0)))
            {
                return reader.ReadCharacterString(UniversalTagNumber.BMPString, new Asn1Tag(TagClass.ContextSpecific, 0));
            }

            if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 1)))
            {
                return reader.ReadCharacterString(UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 1));
            }

            return null;
        }

        // SpcLink: [0] IMPLICIT IA5String (URL), [1] moniker, [2] EXPLICIT SpcString (file)
        private static (string? Url, string? File) ReadSpcLink(AsnReader reader)
        {
            var tag = reader.PeekTag();

            if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 0)))
            {
                return (reader.ReadCharacterString(UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 0)), null);
            }

            if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 2)))
            {
                return (null, ReadSpcString(reader.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 2, true))));
            }

            return (null, null);
        }
    }
}
