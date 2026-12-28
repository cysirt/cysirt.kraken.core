namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Network Providers": network provider DLLs (loaded by the multiple provider router, also during logon).
    /// </summary>
    internal sealed class CyDataCollectorAutoStartNetworkProviders : CyDataCollectorAutoStartCategory
    {
        private const string OrderKey = @"SYSTEM\CurrentControlSet\Control\NetworkProvider\Order";

        public override string Name => "Network Providers";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            using var orderKey = context.Machine.Open(OrderKey);

            if (orderKey?.GetValue("ProviderOrder") is not string providerOrder)
            {
                return;
            }

            foreach (var provider in providerOrder.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                using var providerKey = context.Machine.Open($@"SYSTEM\CurrentControlSet\Services\{provider}\NetworkProvider");

                var providerPath = providerKey?.GetValue("ProviderPath") as string;

                context.Add(Name, orderKey.Path, provider, providerPath ?? provider, CyExecutablePath.FromModuleName(providerPath), true, providerKey?.LastWriteTime ?? orderKey.LastWriteTime);
            }
        }
    }
}
