using Windows.Win32;
using Windows.Win32.Networking.ActiveDirectory;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal static class CyDomainRole
    {
        /// <param name="domainName">NetBIOS name of the domain or workgroup, null if not known.</param>
        public static unsafe bool IsDomainController(out string? domainName)
        {
            domainName = null;

            byte* info = null;

            try
            {
                if (PInvoke.DsRoleGetPrimaryDomainInformation(null, DSROLE_PRIMARY_DOMAIN_INFO_LEVEL.DsRolePrimaryDomainInfoBasic, &info) == PInvoke.NERR_Success && info != null)
                {
                    var basicInfo = (DSROLE_PRIMARY_DOMAIN_INFO_BASIC*)info;

                    domainName = basicInfo->DomainNameFlat.ToString();

                    return basicInfo->MachineRole is DSROLE_MACHINE_ROLE.DsRole_RolePrimaryDomainController or DSROLE_MACHINE_ROLE.DsRole_RoleBackupDomainController;
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Detection of the domain controller role failed (reason: \"{e.ToMessage()}\")");
            }
            finally
            {
                if (info != null)
                {
                    PInvoke.DsRoleFreeMemory(info);
                }
            }

            return false;
        }
    }
}
