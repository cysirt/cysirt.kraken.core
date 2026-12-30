namespace cysirt.kraken.core
{
    internal class CyDataLogonSession : ICyDataLogonSession
    {
        public string? LogonId { get; set; }
        public string? User { get; set; }
        public string? Domain { get; set; }
        public string? Sid { get; set; }
        public string? LogonType { get; set; }
        public string? AuthenticationPackage { get; set; }
        public string? LogonTime { get; set; }
        public string? LogonServer { get; set; }
        public string? DnsDomain { get; set; }
        public string? UserPrincipalName { get; set; }
        public int? SessionId { get; set; }
        public ICyDataTerminalSession? TerminalSession { get; set; }
    }
}
