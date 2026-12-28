namespace cysirt.kraken.core
{
    internal class CyDataAuditPolicySetting : ICyDataAuditPolicySetting
    {
        public string? Category { get; set; }
        public string? Subcategory { get; set; }
        public string? SubcategoryGuid { get; set; }
        public bool Success { get; set; }
        public bool Failure { get; set; }
    }
}
