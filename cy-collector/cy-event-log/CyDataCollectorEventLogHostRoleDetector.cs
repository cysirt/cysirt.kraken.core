using System.ServiceProcess;
using Windows.Win32;
using Windows.Win32.Networking.ActiveDirectory;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Detects the server roles of the system (domain controller, DNS, DHCP, IIS, SQL Server, Exchange, certificate authority).
    /// </summary>
    internal static class CyDataCollectorEventLogHostRoleDetector
    {
        public static CyDataCollectorEventLogHostRole Detect()
        {
            var roles = IsDomainController() ? CyDataCollectorEventLogHostRole.DomainController : CyDataCollectorEventLogHostRole.None;

            string[] services;

            try
            {
                services = [.. ServiceController.GetServices().Select(service =>
                {
                    using (service)
                    {
                        return service.ServiceName;
                    }
                })];
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Detection of server roles failed (reason: \"{e.ToMessage()}\")");

                return roles;
            }

            bool HasService(string name) => services.Any(service => service.Equals(name, StringComparison.OrdinalIgnoreCase));
            bool HasServicePrefix(string prefix) => services.Any(service => service.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

            if (HasService("NTDS")) roles |= CyDataCollectorEventLogHostRole.DomainController;
            if (HasService("DNS")) roles |= CyDataCollectorEventLogHostRole.DnsServer;
            if (HasService("DHCPServer")) roles |= CyDataCollectorEventLogHostRole.DhcpServer;
            if (HasService("W3SVC") || HasService("WAS")) roles |= CyDataCollectorEventLogHostRole.InternetInformationServer;
            if (HasService("MSSQLSERVER") || HasServicePrefix("MSSQL$")) roles |= CyDataCollectorEventLogHostRole.SqlServer;
            if (HasServicePrefix("MSExchange")) roles |= CyDataCollectorEventLogHostRole.ExchangeServer;
            if (HasService("CertSvc")) roles |= CyDataCollectorEventLogHostRole.CertificateAuthority;

            return roles;
        }

        private static unsafe bool IsDomainController()
        {
            byte* info = null;

            try
            {
                if (PInvoke.DsRoleGetPrimaryDomainInformation(null, DSROLE_PRIMARY_DOMAIN_INFO_LEVEL.DsRolePrimaryDomainInfoBasic, &info) == PInvoke.NERR_Success && info != null)
                {
                    var role = ((DSROLE_PRIMARY_DOMAIN_INFO_BASIC*)info)->MachineRole;

                    return role is DSROLE_MACHINE_ROLE.DsRole_RolePrimaryDomainController or DSROLE_MACHINE_ROLE.DsRole_RoleBackupDomainController;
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
