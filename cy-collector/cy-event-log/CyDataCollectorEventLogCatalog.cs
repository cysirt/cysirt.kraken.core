namespace cysirt.kraken.core
{
    /// <summary>
    /// Server roles that add role specific events to the catalog.
    /// </summary>
    [Flags]
    internal enum CyDataCollectorEventLogHostRole
    {
        None = 0,
        DomainController = 1 << 0,
        DhcpServer = 1 << 1,
        InternetInformationServer = 1 << 2,
        SqlServer = 1 << 3,
        ExchangeServer = 1 << 4,
        DnsServer = 1 << 5,
        CertificateAuthority = 1 << 6
    }

    /// <summary>
    /// An event of the catalog.
    /// </summary>
    /// <param name="Provider">Null for all providers; needed where providers share event ids, e.g. System.</param>
    /// <param name="EventId">Null for all events of the channel.</param>
    /// <param name="Role">None for every system.</param>
    internal sealed record CyDataCollectorEventLogEvent(string Channel, string? Provider, int? EventId, string Category, string? Description, CyDataCollectorEventLogHostRole Role);

    /// <summary>
    /// Catalog of forensically relevant events.
    /// </summary>
    internal static class CyDataCollectorEventLogCatalog
    {
        private const string SecurityChannel = "Security";
        private const string SystemChannel = "System";
        private const string ApplicationChannel = "Application";

        private static class Category
        {
            public const string Logon = "Logon";
            public const string Authentication = "Authentication";
            public const string AccountManagement = "Account Management";
            public const string CredentialAccess = "Credential Access";
            public const string ProcessExecution = "Process Execution";
            public const string Service = "Service";
            public const string ScheduledTask = "Scheduled Task";
            public const string PolicyChange = "Policy Change";
            public const string LogTampering = "Log Tampering";
            public const string ObjectAccess = "Object Access";
            public const string NetworkShare = "Network Share";
            public const string Firewall = "Firewall";
            public const string Network = "Network";
            public const string Device = "Device";
            public const string PowerShell = "PowerShell";
            public const string RemoteAccess = "Remote Access";
            public const string Persistence = "Persistence";
            public const string ApplicationControl = "Application Control";
            public const string Antivirus = "Antivirus";
            public const string SoftwareInstallation = "Software Installation";
            public const string System = "System";
            public const string DirectoryService = "Directory Service";
            public const string ServerRole = "Server Role";
            public const string Sysmon = "Sysmon";
        }

        public static IReadOnlyList<CyDataCollectorEventLogEvent> Events { get; } = Create();

        public static IEnumerable<CyDataCollectorEventLogEvent> GetEvents(CyDataCollectorEventLogHostRole roles) =>
            Events.Where(item => item.Role == CyDataCollectorEventLogHostRole.None || roles.HasFlag(item.Role));

        private static List<CyDataCollectorEventLogEvent> Create()
        {
            var events = new List<CyDataCollectorEventLogEvent>();

            void Add(string channel, string? provider, string category, params (int Id, string Description)[] items) =>
                events.AddRange(items.Select(item => new CyDataCollectorEventLogEvent(channel, provider, item.Id, category, item.Description, CyDataCollectorEventLogHostRole.None)));

            void AddRole(CyDataCollectorEventLogHostRole role, string channel, string? provider, string category, params (int Id, string Description)[] items) =>
                events.AddRange(items.Select(item => new CyDataCollectorEventLogEvent(channel, provider, item.Id, category, item.Description, role)));

            // All events of a channel
            void AddChannel(string channel, string category, string? description) =>
                events.Add(new CyDataCollectorEventLogEvent(channel, null, null, category, description, CyDataCollectorEventLogHostRole.None));

            // Security (provider Microsoft-Windows-Security-Auditing, log events from Microsoft-Windows-Eventlog)
            Add(SecurityChannel, null, Category.Logon,
                (4624, "An account was successfully logged on"),
                (4625, "An account failed to log on"),
                (4634, "An account was logged off"),
                (4647, "User initiated logoff"),
                (4648, "A logon was attempted using explicit credentials"),
                (4672, "Special privileges assigned to new logon"),
                (4778, "A session was reconnected to a Window Station"),
                (4779, "A session was disconnected from a Window Station"),
                (4800, "The workstation was locked"),
                (4801, "The workstation was unlocked"),
                (4802, "The screen saver was invoked"),
                (4803, "The screen saver was dismissed"),
                (4825, "A user was denied the access to Remote Desktop"),
                (4964, "Special groups have been assigned to a new logon"));

            Add(SecurityChannel, null, Category.Authentication,
                (4768, "A Kerberos authentication ticket (TGT) was requested"),
                (4769, "A Kerberos service ticket was requested"),
                (4770, "A Kerberos service ticket was renewed"),
                (4771, "Kerberos pre-authentication failed"),
                (4772, "A Kerberos authentication ticket request failed"),
                (4773, "A Kerberos service ticket request failed"),
                (4776, "The computer attempted to validate the credentials for an account (NTLM)"),
                (4777, "The domain controller failed to validate the credentials for an account"));

            Add(SecurityChannel, null, Category.AccountManagement,
                (4720, "A user account was created"),
                (4722, "A user account was enabled"),
                (4723, "An attempt was made to change an account's password"),
                (4724, "An attempt was made to reset an account's password"),
                (4725, "A user account was disabled"),
                (4726, "A user account was deleted"),
                (4727, "A security-enabled global group was created"),
                (4728, "A member was added to a security-enabled global group"),
                (4729, "A member was removed from a security-enabled global group"),
                (4730, "A security-enabled global group was deleted"),
                (4731, "A security-enabled local group was created"),
                (4732, "A member was added to a security-enabled local group"),
                (4733, "A member was removed from a security-enabled local group"),
                (4734, "A security-enabled local group was deleted"),
                (4735, "A security-enabled local group was changed"),
                (4737, "A security-enabled global group was changed"),
                (4738, "A user account was changed"),
                (4740, "A user account was locked out"),
                (4741, "A computer account was created"),
                (4742, "A computer account was changed"),
                (4743, "A computer account was deleted"),
                (4754, "A security-enabled universal group was created"),
                (4755, "A security-enabled universal group was changed"),
                (4756, "A member was added to a security-enabled universal group"),
                (4757, "A member was removed from a security-enabled universal group"),
                (4758, "A security-enabled universal group was deleted"),
                (4764, "A group's type was changed"),
                (4765, "SID History was added to an account"),
                (4766, "An attempt to add SID History to an account failed"),
                (4767, "A user account was unlocked"),
                (4780, "The ACL was set on accounts which are members of administrators groups"),
                (4781, "The name of an account was changed"),
                (4794, "An attempt was made to set the Directory Services Restore Mode administrator password"),
                (4798, "A user's local group membership was enumerated"),
                (4799, "A security-enabled local group membership was enumerated"));

            Add(SecurityChannel, null, Category.CredentialAccess,
                (4610, "An authentication package has been loaded by the Local Security Authority"),
                (4611, "A trusted logon process has been registered with the Local Security Authority"),
                (4614, "A notification package has been loaded by the Security Account Manager"),
                (4622, "A security package has been loaded by the Local Security Authority"),
                (4692, "Backup of data protection master key was attempted"),
                (4693, "Recovery of data protection master key was attempted"),
                (4782, "The password hash of an account was accessed"),
                (5376, "Credential Manager credentials were backed up"),
                (5377, "Credential Manager credentials were restored from a backup"),
                (5379, "Credential Manager credentials were read"),
                (5381, "Vault credentials were read"),
                (5382, "Vault credentials were read"));

            Add(SecurityChannel, null, Category.ProcessExecution,
                (4688, "A new process has been created"),
                (4689, "A process has exited"),
                (4696, "A primary token was assigned to process"));

            Add(SecurityChannel, null, Category.Service,
                (4697, "A service was installed in the system"));

            Add(SecurityChannel, null, Category.ScheduledTask,
                (4698, "A scheduled task was created"),
                (4699, "A scheduled task was deleted"),
                (4700, "A scheduled task was enabled"),
                (4701, "A scheduled task was disabled"),
                (4702, "A scheduled task was updated"));

            Add(SecurityChannel, null, Category.PolicyChange,
                (4657, "A registry value was modified"),
                (4670, "Permissions on an object were changed"),
                (4703, "A user right was adjusted"),
                (4704, "A user right was assigned"),
                (4705, "A user right was removed"),
                (4706, "A new trust was created to a domain"),
                (4707, "A trust to a domain was removed"),
                (4713, "Kerberos policy was changed"),
                (4715, "The audit policy (SACL) on an object was changed"),
                (4716, "Trusted domain information was modified"),
                (4719, "System audit policy was changed"),
                (4739, "Domain policy was changed"),
                (4817, "Auditing settings on object were changed"),
                (4902, "The per-user audit policy table was created"),
                (4904, "An attempt was made to register a security event source"),
                (4905, "An attempt was made to unregister a security event source"),
                (4906, "The CrashOnAuditFail value has changed"),
                (4907, "Auditing settings on object were changed"),
                (4912, "Per user audit policy was changed"));

            Add(SecurityChannel, null, Category.LogTampering,
                (1100, "The event logging service has shut down"),
                (1102, "The audit log was cleared"),
                (1104, "The security log is now full"),
                (1108, "The event logging service encountered an error"),
                (4616, "The system time was changed"));

            Add(SecurityChannel, null, Category.ObjectAccess,
                (4656, "A handle to an object was requested"),
                (4660, "An object was deleted"),
                (4663, "An attempt was made to access an object"),
                (4664, "An attempt was made to create a hard link"));

            Add(SecurityChannel, null, Category.NetworkShare,
                (5140, "A network share object was accessed"),
                (5142, "A network share object was added"),
                (5143, "A network share object was modified"),
                (5144, "A network share object was deleted"),
                (5145, "A network share object was checked to see whether client can be granted desired access"));

            Add(SecurityChannel, null, Category.Firewall,
                (4946, "A change has been made to Windows Firewall exception list. A rule was added"),
                (4947, "A change has been made to Windows Firewall exception list. A rule was modified"),
                (4948, "A change has been made to Windows Firewall exception list. A rule was deleted"),
                (4950, "A Windows Firewall setting has changed"),
                (5024, "The Windows Firewall Service has started successfully"),
                (5025, "The Windows Firewall Service has been stopped"),
                (5031, "The Windows Firewall Service blocked an application from accepting incoming connections on the network"),
                (5156, "The Windows Filtering Platform has permitted a connection"),
                (5157, "The Windows Filtering Platform has blocked a connection"),
                (5158, "The Windows Filtering Platform has permitted a bind to a local port"));

            Add(SecurityChannel, null, Category.Device,
                (6416, "A new external device was recognized by the system"),
                (6419, "A request was made to disable a device"),
                (6420, "A device was disabled"),
                (6421, "A request was made to enable a device"),
                (6422, "A device was enabled"),
                (6423, "The installation of this device is forbidden by system policy"),
                (6424, "The installation of this device was allowed, after having previously been forbidden by policy"));

            Add(SecurityChannel, null, Category.System,
                (4608, "Windows is starting up"),
                (4609, "Windows is shutting down"),
                (4826, "Boot Configuration Data loaded"),
                (5038, "Code integrity determined that the image hash of a file is not valid"),
                (6281, "Code Integrity determined that the page hashes of an image file are not valid"));

            AddRole(CyDataCollectorEventLogHostRole.DomainController, SecurityChannel, null, Category.DirectoryService,
                (4662, "An operation was performed on an object (e.g. directory replication, DCSync)"),
                (5136, "A directory service object was modified"),
                (5137, "A directory service object was created"),
                (5138, "A directory service object was undeleted"),
                (5139, "A directory service object was moved"),
                (5141, "A directory service object was deleted"));

            AddRole(CyDataCollectorEventLogHostRole.CertificateAuthority, SecurityChannel, null, Category.ServerRole,
                (4886, "Certificate Services received a certificate request"),
                (4887, "Certificate Services approved a certificate request and issued a certificate"),
                (4888, "Certificate Services denied a certificate request"),
                (4890, "The certificate manager settings for Certificate Services changed"));

            // System (providers share event ids, so every rule has a provider)
            Add(SystemChannel, "Microsoft-Windows-Eventlog", Category.LogTampering,
                (104, "The event log was cleared"));

            Add(SystemChannel, "EventLog", Category.System,
                (6005, "The event log service was started"),
                (6006, "The event log service was stopped"),
                (6008, "The previous system shutdown was unexpected"),
                (6009, "Operating system version at boot"),
                (6013, "System uptime"));

            Add(SystemChannel, "Microsoft-Windows-Kernel-General", Category.System,
                (1, "The system time was changed"),
                (12, "The operating system started"),
                (13, "The operating system is shutting down"));

            Add(SystemChannel, "Microsoft-Windows-Kernel-Power", Category.System,
                (41, "The system has rebooted without cleanly shutting down first"),
                (42, "The system is entering sleep"),
                (107, "The system has resumed from sleep"),
                (109, "The kernel power manager has initiated a shutdown transition"));

            Add(SystemChannel, "User32", Category.System,
                (1074, "A process or user initiated a restart or shutdown"),
                (1076, "Reason for the last unexpected shutdown"));

            Add(SystemChannel, "Microsoft-Windows-Winlogon", Category.Logon,
                (7001, "User logon notification"),
                (7002, "User logoff notification"));

            Add(SystemChannel, "Service Control Manager", Category.Service,
                (7000, "A service failed to start"),
                (7001, "A service depends on another service which failed to start"),
                (7009, "A timeout was reached while waiting for a service to connect"),
                (7011, "A timeout was reached while waiting for a transaction response from a service"),
                (7022, "A service hung on starting"),
                (7023, "A service terminated with an error"),
                (7024, "A service terminated with a service-specific error"),
                (7026, "A boot-start or system-start driver failed to load"),
                (7031, "A service terminated unexpectedly, a corrective action will be taken"),
                (7032, "The service control manager tried to take a corrective action and failed"),
                (7034, "A service terminated unexpectedly"),
                (7035, "A control was sent to a service"),
                (7036, "A service entered a state"),
                (7040, "The start type of a service was changed"),
                (7045, "A service was installed in the system"));

            Add(SystemChannel, "Microsoft-Windows-UserPnp", Category.Device,
                (20001, "Driver management concluded the process to install a driver for a device"),
                (20003, "Driver management has concluded the process to add a service for a device"));

            Add(SystemChannel, "NETLOGON", Category.Authentication,
                (5827, "The Netlogon service denied a vulnerable Netlogon secure channel connection from a machine account"),
                (5828, "The Netlogon service denied a vulnerable Netlogon secure channel connection using a trust account"),
                (5829, "The Netlogon service allowed a vulnerable Netlogon secure channel connection"),
                (5830, "The Netlogon service allowed a vulnerable Netlogon secure channel connection because of a group policy (machine account)"),
                (5831, "The Netlogon service allowed a vulnerable Netlogon secure channel connection because of a group policy (trust account)"));

            Add(SystemChannel, "Schannel", Category.Network,
                (36874, "A TLS connection request was received with an unsupported protocol version or cipher suite"),
                (36888, "A fatal TLS alert was generated"));

            // Application (providers share event ids, so every rule has a provider)
            Add(ApplicationChannel, "Application Error", Category.ProcessExecution,
                (1000, "An application crashed"));

            Add(ApplicationChannel, "Windows Error Reporting", Category.ProcessExecution,
                (1001, "Windows Error Reporting fault bucket"));

            Add(ApplicationChannel, "Application Hang", Category.ProcessExecution,
                (1002, "An application stopped responding"));

            Add(ApplicationChannel, "MsiInstaller", Category.SoftwareInstallation,
                (1033, "A product was installed"),
                (1034, "A product was removed"),
                (11707, "Installation completed successfully"),
                (11708, "Installation failed"),
                (11724, "Removal completed successfully"));

            Add(ApplicationChannel, "ESENT", Category.CredentialAccess,
                (216, "A database location change was detected (e.g. copy of ntds.dit)"),
                (325, "The database engine created a new database"),
                (326, "The database engine attached a database"),
                (327, "The database engine detached a database"));

            AddRole(CyDataCollectorEventLogHostRole.SqlServer, ApplicationChannel, null, Category.ServerRole,
                (15457, "SQL Server configuration option changed (e.g. xp_cmdshell)"),
                (18453, "SQL Server login succeeded (Windows authentication)"),
                (18454, "SQL Server login succeeded (SQL Server authentication)"),
                (18456, "SQL Server login failed"),
                (33205, "SQL Server audit event"));

            // PowerShell
            Add("Windows PowerShell", null, Category.PowerShell,
                (400, "PowerShell engine started"),
                (403, "PowerShell engine stopped"),
                (600, "PowerShell provider started"),
                (800, "PowerShell pipeline execution details"));

            foreach (var channel in new[] { "Microsoft-Windows-PowerShell/Operational", "PowerShellCore/Operational" })
            {
                Add(channel, null, Category.PowerShell,
                    (4103, "PowerShell pipeline execution (module logging)"),
                    (4104, "PowerShell script block logged"),
                    (4105, "PowerShell script block invocation started"),
                    (4106, "PowerShell script block invocation completed"),
                    (40961, "PowerShell console is starting up"),
                    (40962, "PowerShell console is ready for user input"),
                    (53504, "PowerShell named pipe IPC started (remoting)"));
            }

            // Remote access
            Add("Microsoft-Windows-WinRM/Operational", null, Category.RemoteAccess,
                (6, "Creating a WSMan session (client)"),
                (91, "Creating a WSMan shell on the server"),
                (142, "A WSMan operation failed"),
                (161, "The WinRM client cannot process the request"),
                (168, "Authenticating the user (WinRM)"));

            Add("Microsoft-Windows-TerminalServices-LocalSessionManager/Operational", null, Category.RemoteAccess,
                (21, "Remote Desktop session logon succeeded"),
                (22, "Remote Desktop shell start notification received"),
                (23, "Remote Desktop session logoff succeeded"),
                (24, "Remote Desktop session has been disconnected"),
                (25, "Remote Desktop session reconnection succeeded"),
                (39, "Remote Desktop session has been disconnected by another session"),
                (40, "Remote Desktop session has been disconnected (reason code)"),
                (41, "Remote Desktop begin session arbitration"));

            Add("Microsoft-Windows-TerminalServices-RemoteConnectionManager/Operational", null, Category.RemoteAccess,
                (261, "Remote Desktop listener received a connection"),
                (1149, "Remote Desktop user authentication succeeded"));

            Add("Microsoft-Windows-RemoteDesktopServices-RdpCoreTS/Operational", null, Category.RemoteAccess,
                (98, "A TCP connection has been successfully established"),
                (131, "The server accepted a new TCP connection from a client"),
                (140, "A connection from a client failed (e.g. wrong credentials)"));

            Add("Microsoft-Windows-TerminalServices-RDPClient/Operational", null, Category.RemoteAccess,
                (1024, "The Remote Desktop client is trying to connect to a server (outgoing)"),
                (1026, "The Remote Desktop client has been disconnected from the server"),
                (1027, "The Remote Desktop client connected to the domain"),
                (1029, "Base64(SHA256(UserName)) of the Remote Desktop client user"),
                (1102, "The Remote Desktop client has initiated a multi-transport connection to the server"));

            Add("Microsoft-Windows-SMBServer/Security", null, Category.NetworkShare,
                (551, "SMB session authentication failure"),
                (1006, "The share denied access to the client"),
                (1007, "The share denied anonymous access to the client"),
                (1009, "The server denied anonymous access to the client"));

            Add("Microsoft-Windows-SMBClient/Security", null, Category.NetworkShare,
                (31001, "Failed logon to a server (SMB client)"),
                (31010, "The SMB client failed to connect to the share"));

            AddChannel("OpenSSH/Operational", Category.RemoteAccess, "OpenSSH server event");

            // Persistence and execution
            Add("Microsoft-Windows-TaskScheduler/Operational", null, Category.ScheduledTask,
                (100, "Task started"),
                (102, "Task completed"),
                (106, "Task registered"),
                (110, "Task triggered by user"),
                (129, "Created task process"),
                (140, "Task registration updated"),
                (141, "Task registration deleted"),
                (142, "Task disabled"),
                (200, "Action started"),
                (201, "Action completed"));

            Add("Microsoft-Windows-WMI-Activity/Operational", null, Category.Persistence,
                (5857, "WMI provider started"),
                (5858, "WMI client operation failed"),
                (5859, "WMI event consumer activity (subscription)"),
                (5860, "Temporary WMI event subscription registered"),
                (5861, "Permanent WMI event subscription (consumer to filter binding) registered"));

            Add("Microsoft-Windows-Shell-Core/Operational", null, Category.Persistence,
                (9707, "Started execution of a Run/RunOnce registry command"),
                (9708, "Finished execution of a Run/RunOnce registry command"));

            Add("Microsoft-Windows-Bits-Client/Operational", null, Category.Persistence,
                (3, "BITS job created"),
                (4, "BITS job transferred"),
                (59, "BITS started a transfer"),
                (60, "BITS stopped a transfer"),
                (61, "BITS transfer error"));

            // Application control and antivirus
            Add("Microsoft-Windows-AppLocker/EXE and DLL", null, Category.ApplicationControl,
                (8002, "AppLocker allowed an executable or DLL to run"),
                (8003, "AppLocker would have prevented an executable or DLL from running (audit)"),
                (8004, "AppLocker prevented an executable or DLL from running"));

            Add("Microsoft-Windows-AppLocker/MSI and Script", null, Category.ApplicationControl,
                (8005, "AppLocker allowed a script or MSI to run"),
                (8006, "AppLocker would have prevented a script or MSI from running (audit)"),
                (8007, "AppLocker prevented a script or MSI from running"));

            Add("Microsoft-Windows-AppLocker/Packaged app-Execution", null, Category.ApplicationControl,
                (8020, "AppLocker allowed a packaged app to run"),
                (8021, "AppLocker would have prevented a packaged app from running (audit)"),
                (8022, "AppLocker prevented a packaged app from running"));

            Add("Microsoft-Windows-AppLocker/Packaged app-Deployment", null, Category.ApplicationControl,
                (8023, "AppLocker allowed a packaged app installation"),
                (8024, "AppLocker would have prevented a packaged app installation (audit)"),
                (8025, "AppLocker prevented a packaged app installation"));

            Add("Microsoft-Windows-CodeIntegrity/Operational", null, Category.ApplicationControl,
                (3033, "Code integrity: an image did not meet the signing level requirements"),
                (3034, "Code integrity: an image would not have met the signing level requirements (audit)"),
                (3063, "Code integrity: an image did not meet the shared section security requirements"),
                (3064, "Code integrity: an image would not have met the shared section security requirements (audit)"),
                (3076, "Code integrity (WDAC): an image would have been blocked (audit)"),
                (3077, "Code integrity (WDAC): an image was blocked"),
                (3089, "Code integrity signature information"),
                (3099, "Code integrity policy was activated"));

            Add("Microsoft-Windows-Windows Defender/Operational", null, Category.Antivirus,
                (1006, "Malware or other potentially unwanted software was detected"),
                (1007, "An action was taken to protect the system from malware"),
                (1008, "An action to protect the system from malware failed"),
                (1009, "An item was restored from quarantine"),
                (1013, "The malware detection history was deleted"),
                (1015, "Suspicious behavior was detected"),
                (1116, "Malware or other potentially unwanted software was detected"),
                (1117, "An action was taken to protect the system from malware"),
                (1118, "An action to protect the system from malware failed"),
                (1119, "A critical error occurred when taking an action on malware"),
                (1121, "An attack surface reduction rule blocked an operation"),
                (1122, "An attack surface reduction rule would have blocked an operation (audit)"),
                (1125, "Network protection would have blocked a connection (audit)"),
                (1126, "Network protection blocked a connection"),
                (2000, "The security intelligence was updated"),
                (2001, "The security intelligence update failed"),
                (3002, "Real-time protection encountered an error and failed"),
                (5001, "Real-time protection is disabled"),
                (5004, "The real-time protection configuration changed"),
                (5007, "The antimalware platform configuration changed (e.g. exclusions)"),
                (5008, "The antimalware engine encountered an error and failed"),
                (5010, "Scanning for malware and other potentially unwanted software is disabled"),
                (5012, "Scanning for viruses is disabled"),
                (5013, "Tamper protection blocked a change"),
                (5101, "The antimalware platform is expired"));

            Add("Microsoft-Windows-Sense/Operational", null, Category.Antivirus,
                (1, "Microsoft Defender for Endpoint sensor event"),
                (5, "Microsoft Defender for Endpoint sensor event"));

            // Sysmon: every event is relevant (its configuration already filters)
            AddChannel("Microsoft-Windows-Sysmon/Operational", Category.Sysmon, null);

            Add("Microsoft-Windows-Sysmon/Operational", null, Category.Sysmon,
                (1, "Process creation"),
                (2, "A process changed a file creation time"),
                (3, "Network connection"),
                (4, "Sysmon service state changed"),
                (5, "Process terminated"),
                (6, "Driver loaded"),
                (7, "Image loaded"),
                (8, "CreateRemoteThread"),
                (9, "RawAccessRead"),
                (10, "ProcessAccess"),
                (11, "FileCreate"),
                (12, "Registry object added or deleted"),
                (13, "Registry value set"),
                (14, "Registry object renamed"),
                (15, "FileCreateStreamHash"),
                (16, "Sysmon configuration change"),
                (17, "Pipe created"),
                (18, "Pipe connected"),
                (19, "WMI event filter activity"),
                (20, "WMI event consumer activity"),
                (21, "WMI event consumer to filter activity"),
                (22, "DNS query"),
                (23, "File delete archived"),
                (24, "Clipboard changed"),
                (25, "Process tampering"),
                (26, "File delete logged"),
                (27, "File block executable"),
                (28, "File block shredding"),
                (29, "File executable detected"),
                (255, "Sysmon error"));

            // Firewall (2004-2006 older, 2097/2099/2052/2059 newer Windows versions)
            Add("Microsoft-Windows-Windows Firewall With Advanced Security/Firewall", null, Category.Firewall,
                (2003, "A Windows Firewall profile setting was changed"),
                (2004, "A rule was added to the Windows Firewall exception list"),
                (2005, "A rule was modified in the Windows Firewall exception list"),
                (2006, "A rule was deleted from the Windows Firewall exception list"),
                (2033, "All rules were deleted from the Windows Firewall exception list"),
                (2052, "A Windows Firewall rule was deleted"),
                (2059, "A Windows Firewall rule was deleted"),
                (2071, "A Windows Firewall rule was changed"),
                (2097, "A rule was added to the Windows Firewall exception list"),
                (2099, "A rule was modified in the Windows Firewall exception list"));

            // Devices and storage
            Add("Microsoft-Windows-Partition/Diagnostic", null, Category.Device,
                (1006, "A storage device was connected (model, serial number, partition table)"));

            Add("Microsoft-Windows-Kernel-PnP/Configuration", null, Category.Device,
                (400, "A device was configured"),
                (410, "A device was started"),
                (430, "A device requires further installation"));

            Add("Microsoft-Windows-DriverFrameworks-UserMode/Operational", null, Category.Device,
                (2003, "The driver framework received a device load request"),
                (2100, "The driver framework received a Plug and Play operation"),
                (2102, "The driver framework finished a Plug and Play operation"));

            Add("Microsoft-Windows-VHDMP-Operational", null, Category.Device,
                (1, "A virtual disk (VHD, VHDX or ISO) was surfaced"),
                (2, "A virtual disk (VHD, VHDX or ISO) was removed"),
                (12, "A virtual disk (VHD, VHDX or ISO) was attached"),
                (22, "A virtual disk (VHD, VHDX or ISO) was detached"),
                (25, "A virtual disk (VHD, VHDX or ISO) was opened"));

            // Network
            Add("Microsoft-Windows-NetworkProfile/Operational", null, Category.Network,
                (10000, "Network connected"),
                (10001, "Network disconnected"));

            Add("Microsoft-Windows-WLAN-AutoConfig/Operational", null, Category.Network,
                (8001, "Connected to a wireless network"),
                (8002, "Connecting to a wireless network failed"),
                (8003, "Disconnected from a wireless network"));

            Add("Microsoft-Windows-DNS-Client/Operational", null, Category.Network,
                (3006, "DNS query called"),
                (3008, "DNS query completed"),
                (3010, "DNS query sent to server"),
                (3011, "DNS response received from server"));

            Add("Microsoft-Windows-PrintService/Operational", null, Category.Device,
                (307, "A document was printed"));

            Add("Microsoft-Windows-PrintService/Admin", null, Category.Persistence,
                (316, "A printer driver was added"),
                (808, "The print spooler failed to load a plug-in module"));

            // Further system events
            Add("Microsoft-Windows-GroupPolicy/Operational", null, Category.PolicyChange,
                (4000, "Group policy processing started"),
                (5312, "List of applicable group policy objects"));

            Add("Microsoft-Windows-CAPI2/Operational", null, Category.System,
                (11, "Certificate chain building"),
                (13, "Certificate trust verification"));

            Add("Microsoft-Windows-NTFS/Operational", null, Category.System,
                (2, "NTFS volume event"),
                (98, "NTFS volume health check"),
                (137, "NTFS transaction resource manager event"));

            Add("Microsoft-Windows-User Device Registration/Admin", null, Category.Authentication,
                (360, "Windows Hello for Business provisioning"),
                (362, "Windows Hello for Business provisioning prerequisites"));

            // Server roles
            AddRole(CyDataCollectorEventLogHostRole.DomainController, "Directory Service", null, Category.DirectoryService,
                (1644, "LDAP query (expensive or inefficient search)"),
                (2886, "LDAP signing is not required"),
                (2887, "Number of unsigned or clear text LDAP binds"),
                (2889, "A client performed an unsigned or clear text LDAP bind"));

            AddRole(CyDataCollectorEventLogHostRole.DnsServer, "DNS Server", null, Category.Persistence,
                (150, "The DNS server could not load a plug-in DLL (ServerLevelPluginDll)"),
                (770, "The DNS server loaded a plug-in DLL (ServerLevelPluginDll)"));

            AddRole(CyDataCollectorEventLogHostRole.DnsServer, "Microsoft-Windows-DNSServer/Audit", null, Category.ServerRole,
                (541, "A DNS server setting was changed"));

            AddRole(CyDataCollectorEventLogHostRole.DhcpServer, "Microsoft-Windows-DHCP-Server/Operational", null, Category.ServerRole,
                (1042, "DHCP server event"),
                (1044, "DHCP server event"),
                (1050, "DHCP server event"),
                (1051, "DHCP server event"),
                (1052, "DHCP server event"),
                (1063, "DHCP server event"));

            AddRole(CyDataCollectorEventLogHostRole.InternetInformationServer, "Microsoft-IIS-Configuration/Operational", null, Category.ServerRole,
                (29, "The IIS configuration was changed"),
                (50, "The IIS configuration was changed"));

            AddRole(CyDataCollectorEventLogHostRole.ExchangeServer, "MSExchange Management", null, Category.ServerRole,
                (1, "An Exchange management cmdlet was executed"),
                (6, "An Exchange management cmdlet failed"));

            return events;
        }
    }
}
