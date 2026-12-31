namespace cysirt.kraken.core
{
    /// <summary>
    /// A local user account, on a domain controller an account of the domain.
    /// </summary>
    public interface ICyDataUserAccount
    {
        /// <summary>Null if the account never expires.</summary>
        string? AccountExpirationDate { get; }

        string[]? AccountType { get; }

        int BadLogonCount { get; }

        /// <summary>E.g. "PC\Administrator", on a domain controller "DOMAIN\Administrator".</summary>
        string? Caption { get; }

        string? Description { get; }

        bool Disabled { get; }

        string? Domain { get; }

        string? LastLogon { get; }

        /// <summary>To the second, from the age of the password; null if the password was never set.</summary>
        string? LastPasswordSet { get; }

        bool LocalAccount { get; }

        bool Lockout { get; }

        string? Name { get; }

        bool PasswordChangeable { get; }

        bool PasswordExpires { get; }

        bool PasswordRequired { get; }

        /// <summary>E.g. "Administrator", "User", "Guest".</summary>
        string? Role { get; }

        /// <summary>
        /// Local groups, also through nested groups; on a domain controller also the global and universal groups the account
        /// is a direct member of (names in the language of the system).
        /// </summary>
        string[]? Groups { get; }

        string? SamAccountName { get; }

        string? Sid { get; }

        /// <summary>E.g. "User".</summary>
        string? SidType { get; }
    }
}
