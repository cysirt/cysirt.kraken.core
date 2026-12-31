using System.ServiceProcess;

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
            var roles = CyDomainRole.IsDomainController(out _) ? CyDataCollectorEventLogHostRole.DomainController : CyDataCollectorEventLogHostRole.None;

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
    }
}
