# cysirt.kraken.core

Collection engine of CYSIRT Kraken, a Windows forensic data collector for digital forensics and incident response (DFIR). This .NET library gathers live response and triage data from a running Windows system and powers the console and the UI edition.

## What it does

- **Collects 19 data sets in the order of volatility (RFC 3227):** TCP connections, UDP endpoints, processes with command lines and loaded modules, DNS cache, network configuration, logon sessions, services, drivers, user accounts, security configuration, USB devices, auto-start entries, Application Compatibility Cache (ShimCache), AmCache, Prefetch, user activity, browser history, Windows Event Log (including Sysmon) and NTFS USN journal
- **Describes referenced files:** MD5, SHA-1, SHA-256 and SHA-512 hashes, entropy, version information, PE header data and Authenticode signature, embedded or from a catalog
- **Limits large data sets:** Prefetch, browser history, event log and USN journal to the last days
- **Saves the results:** SQLite database, one JSON file or one JSON file per data set, several at once and optionally compressed
- **Records the collection:** the output lists for every data set whether it was collected, empty, failed or not selected, with its warnings
- **Protects volatile data:** a failing data set doesn't stop the run, and a data set that a format can't save goes to its own JSON file instead
- **Supports its applications:** progress reporting, and cancelling within seconds that removes the output of the run

## Requirements

64-bit Windows 10, Windows 11, Windows Server 2016 and later, or 32-bit Windows 10. The library is built into the self-contained executables of the console and UI edition, so the examined system needs no .NET installation. Administrator rights are recommended; without them, some data sets are skipped or incomplete.

## Related projects

- [cysirt.kraken.console](https://github.com/cysirt/cysirt.kraken.console): console edition
- [cysirt.kraken.ui](https://github.com/cysirt/cysirt.kraken.ui): UI edition
- [cysirt.foundation](https://github.com/cysirt/cysirt.foundation): base library

## License

MIT License, see [LICENSE](LICENSE).
