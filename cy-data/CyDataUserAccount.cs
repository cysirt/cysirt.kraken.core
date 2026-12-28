namespace cysirt.kraken.core
{
    internal class CyDataUserAccount : ICyDataUserAccount
    {
        public string? AccountExpirationDate { get; set; }
        public string[]? AccountType { get; set; }
        public int BadLogonCount { get; set; }
        public string? Caption { get; set; }
        public string? Description { get; set; }
        public bool Disabled { get; set; }
        public string? Domain { get; set; }
        public string? LastLogon { get; set; }
        public string? LastPasswordSet { get; set; }
        public bool LocalAccount { get; set; }
        public bool Lockout { get; set; }
        public string? Name { get; set; }
        public bool PasswordChangeable { get; set; }
        public bool PasswordExpires { get; set; }
        public bool PasswordRequired { get; set; }
        public string? Role { get; set; }
        public string[]? Groups { get; set; }
        public string? SamAccountName { get; set; }
        public string? Sid { get; set; }
        public string? SidType { get; set; }
    }
}
