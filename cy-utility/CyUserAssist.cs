using System.Buffers.Binary;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Reads UserAssist: programs a user started through the Explorer (start menu, desktop, folder windows).
    /// </summary>
    internal static class CyUserAssist
    {
        private const string UserAssistKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist";

        // Counters of the session instead of a program
        private const string SessionPrefix = "UEME_";

        // Format of Windows 7 and later
        private const int DataLength = 72;
        private const int RunCountOffset = 4;
        private const int FocusCountOffset = 8;
        private const int FocusTimeOffset = 12;
        private const int LastRunOffset = 60;

        // Known folder ids at the start of the names; a path starting with "%" is relative to the user
        private static readonly Dictionary<string, string> KnownFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            ["{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}"] = @"%SystemRoot%\System32",
            ["{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}"] = @"%SystemRoot%\SysWOW64",
            ["{F38BF404-1D43-42F2-9305-67DE0B28FC23}"] = "%SystemRoot%",
            ["{6D809377-6AF0-444B-8957-A3773F02200E}"] = "%ProgramW6432%",
            ["{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}"] = "%ProgramFiles(x86)%",
            ["{905E63B6-C1BF-494E-B29C-65B732D3D21A}"] = "%ProgramFiles%",
            ["{6365D5A7-0F0D-45E5-87F6-0DA56B6A4F7D}"] = "%CommonProgramW6432%",
            ["{DE974D24-D9C6-4D3E-BF91-F4455120B917}"] = "%CommonProgramFiles(x86)%",
            ["{0139D44E-6AFE-49F2-8690-3DAFCAE6FFB8}"] = @"%ProgramData%\Microsoft\Windows\Start Menu\Programs",
            ["{A77F5D77-2E2B-44C3-A6A2-ABA601054A51}"] = @"%APPDATA%\Microsoft\Windows\Start Menu\Programs",
            ["{9E3995AB-1F9C-4F13-B827-48B24B6C7174}"] = @"%APPDATA%\Microsoft\Internet Explorer\Quick Launch\User Pinned",
            ["{52A4F021-7B75-48A9-9F6B-4B87A210BC8F}"] = @"%APPDATA%\Microsoft\Internet Explorer\Quick Launch",
            ["{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"] = @"%USERPROFILE%\Desktop",
            ["{374DE290-123F-4565-9164-39C4925E467B}"] = @"%USERPROFILE%\Downloads",
            ["{FDD39AD0-238F-46AF-ADB4-6C85480369C7}"] = @"%USERPROFILE%\Documents",
            ["{5E6C858F-0E22-4760-9AFE-EA3317B67173}"] = "%USERPROFILE%",
            ["{F1B32785-6FBA-4FCF-9D55-7B8E7F157091}"] = "%LOCALAPPDATA%",
            ["{3EB685DB-65F9-4CF6-A03A-E3EF65729F3D}"] = "%APPDATA%",
            ["{C4AA340D-F20F-4863-AFEF-F87EF2E6BA25}"] = @"%PUBLIC%\Desktop"
        };

        public static List<ICyDataUserActivityProgram> Read(CyUserProfile user)
        {
            var programs = new List<ICyDataUserActivityProgram>();

            using var key = user.Hive?.Open(UserAssistKey);

            foreach (var id in key?.GetSubKeyNames() ?? [])
            {
                using var count = key!.OpenSubKey($@"{id}\Count");

                foreach (var valueName in count?.GetValueNames() ?? [])
                {
                    var name = Rotate13(valueName);

                    if (name.StartsWith(SessionPrefix, StringComparison.Ordinal) || count!.GetValue(valueName) is not byte[] { Length: >= DataLength } data)
                    {
                        continue;
                    }

                    var lastRun = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(LastRunOffset));

                    programs.Add(new CyDataUserActivityProgram
                    {
                        Source = "UserAssist",
                        Path = ResolveFolder(name, user.Variables),
                        RunCount = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(RunCountOffset)),
                        FocusCount = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(FocusCountOffset)),
                        FocusSeconds = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(FocusTimeOffset)) / 1000.0,
                        LastRunTime = lastRun > 0 && lastRun < DateTime.MaxValue.ToFileTimeUtc() ? DateTimeOffset.FromFileTime(lastRun).ToStringIso() : null
                    });
                }
            }

            return programs;
        }

        private static string ResolveFolder(string name, IReadOnlyDictionary<string, string>? variables)
        {
            var separator = name.IndexOf('\\');

            return separator > 0 && KnownFolders.TryGetValue(name[..separator], out var folder)
                ? CyExecutablePath.ExpandEnvironmentVariables(folder, variables) + name[separator..]
                : name;
        }

        private static string Rotate13(string text) => string.Create(text.Length, text, static (span, source) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = source[i] switch
                {
                    >= 'a' and <= 'z' and var c => (char)('a' + (c - 'a' + 13) % 26),
                    >= 'A' and <= 'Z' and var c => (char)('A' + (c - 'A' + 13) % 26),
                    var c => c
                };
            }
        });
    }
}
