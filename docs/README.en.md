# FastGo

[简体中文](../README.md) · Windows x64 · GPL-3.0-only from 2.2.7 ([legacy MIT notice](LICENSE-MIT-legacy.txt))

A WinForms download manager with a shared queue for HTTP(S), FTP(S), SFTP, BitTorrent and eD2k. Paste one URL per line. Use Eco for lower concurrency or Full Speed for more connections. The details view separates discovered peers from active transfers.

Build on Windows 10 or 11 with .NET Framework 4.8 and PowerShell 7. Run **build.cmd**, then **test.ps1**. Start **FastGo.exe**. Optional engines are distributed separately. See [build notes](BUILD.md).

Kad2 lookup is experimental, read-only and disabled without a trusted nodes.dat next to the executable. Real-world Kad interoperability has not been verified. Peer discovery exposes network addresses and file identifiers. Never publish your private queue or credentials in a bug report.

[Performance measurements](BENCHMARKS.md) · [Contributing](../CONTRIBUTING.md) · [License](../LICENSE)

