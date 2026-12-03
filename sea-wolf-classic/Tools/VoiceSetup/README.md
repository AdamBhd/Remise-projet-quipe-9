# Quest and WSL LAN setup

Use [the setup guide](../../Docs/WSL-Quest-LAN-Setup.md) to reproduce the Windows/WSL network settings.

- [wslconfig.example](wslconfig.example): settings to merge into the Windows user's `.wslconfig`.
- [Set-QuestLanFirewall.ps1](Set-QuestLanFirewall.ps1): preview, apply/update, or remove the two scoped firewall rules.

These are explicit machine setup steps. Opening SeaWolf does not run this script or change Windows settings.
