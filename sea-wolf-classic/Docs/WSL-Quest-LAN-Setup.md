# Pipecat on WSL: connect a standalone Quest over the LAN

This guide reproduces the network setup used for SeaWolf's native Unity voice client. Both devices use the same reachable local network. Pipecat runs in WSL on the Windows laptop; the Unity APK runs on the Quest.

The companion repositories use `feature/seawolf-pipecat-webrtc`. For Unity and Pipecat running on one laptop, select **Same Computer**. The standalone Quest uses **Quest to Laptop (LAN)** and the laptop's LAN address.

## Where the settings live

| Setting | Location |
| --- | --- |
| WSL networking | `%USERPROFILE%\.wslconfig` on Windows, outside either Git repository |
| Quest access rules | Windows Hyper-V firewall policy, not a project file |
| Reusable WSL settings | [Tools/VoiceSetup/wslconfig.example](../Tools/VoiceSetup/wslconfig.example) |
| Reusable firewall helper | [Tools/VoiceSetup/Set-QuestLanFirewall.ps1](../Tools/VoiceSetup/Set-QuestLanFirewall.ps1) |
| Unity's packaged connection default | `Assets/Resources/Voice/PipecatClientConfig.asset` |
| Unity's saved per-install preferences | `Application.persistentDataPath/pipecat-client.json` |

Committing the sample and helper makes the setup reproducible. Each teammate still applies the machine settings once with their own laptop and Quest addresses. The application does not configure Windows or the router.

## 1. Enable mirrored networking

Use Windows 11 22H2 or newer with current WSL 2. Check the installed version in Windows PowerShell:

```powershell
wsl --version
```

Back up an existing `%USERPROFILE%\.wslconfig` before editing it. Merge the following keys into their matching sections, preserving unrelated settings and avoiding duplicate sections or keys. If the file does not exist, create it with these contents:

```ini
[wsl2]
networkingMode=mirrored

[experimental]
hostAddressLoopback=true
```

`networkingMode=mirrored` enables direct LAN access to WSL. `hostAddressLoopback=true` also lets Windows reach WSL through an IPv4 address assigned to the laptop; localhost remains available. These settings apply across WSL 2 distributions. See [Microsoft's networking guide](https://learn.microsoft.com/en-us/windows/wsl/networking#mirrored-mode-networking) and [configuration reference](https://learn.microsoft.com/en-us/windows/wsl/wsl-config#experimental-settings).

Save WSL work and stop Pipecat, then run:

```powershell
wsl --shutdown
```

This stops **all running WSL distributions and their processes**. Reopen Ubuntu afterward and check the mode:

```powershell
wsl -d Ubuntu -- wslinfo --networking-mode
```

The result should be `mirrored`. Substitute the distribution name if yours is not Ubuntu.

## 2. Identify the two addresses

On the laptop, run `ipconfig` and use the active Wi-Fi/Ethernet IPv4 address on the router's network. On the Quest, open the connected Wi-Fi network's details and read its IP address.

The following values are examples only. Replace both with your own addresses:

```powershell
$laptopIp = '192.168.1.50'
$questIp = '192.168.1.60'
```

Use the laptop address in Unity. The Quest address identifies which device the firewall allows. A WSL-private NAT address, `127.0.0.1`, or the Quest's own IP is not the laptop LAN destination.

The laptop's trusted router network must already be classified **Private** in Windows. The helper checks this and does not change the network profile.

## 3. Apply the scoped firewall rules

From the Unity repository root in Windows PowerShell, preview the rules:

```powershell
.\Tools\VoiceSetup\Set-QuestLanFirewall.ps1 -LaptopAddress $laptopIp -QuestAddress $questIp -WhatIf
```

The preview does not require administrator rights. To apply, open PowerShell **as Administrator**, return to the Unity repository root, set the two address variables again, and run:

```powershell
.\Tools\VoiceSetup\Set-QuestLanFirewall.ps1 -LaptopAddress $laptopIp -QuestAddress $questIp
```

If local script execution is blocked, launch this single script with a process-local policy instead of changing the global policy:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Tools\VoiceSetup\Set-QuestLanFirewall.ps1 -LaptopAddress $laptopIp -QuestAddress $questIp
```

The helper manages only these named WSL Hyper-V firewall rules:

| Rule | Incoming traffic |
| --- | --- |
| `SeaWolf-Pipecat-Quest-Signaling` | TCP 7860 from the specified Quest to the specified laptop |
| `SeaWolf-Pipecat-Quest-Media` | UDP 1024-65535 from that Quest to that laptop |

Both rules apply only on the **Private** profile. WebRTC chooses UDP ports dynamically, so the UDP rule covers unprivileged ports instead of depending on a port range observed during one WSL boot. The helper preserves default firewall policies and other rules. It validates both private IPv4 addresses, checks the laptop address is assigned, and only updates existing rules with the expected SeaWolf names and WSL identity. See [Microsoft's Hyper-V firewall documentation](https://learn.microsoft.com/en-us/windows/security/operating-system-security/network-security/windows-firewall/hyper-v-firewall).

Rerunning the helper updates those same two rules when an address changes. It does not restart WSL, launch Pipecat, or write Unity settings.

## 4. Start the services and verify the route

In Ubuntu, ensure Ollama is running. If it is not managed by an already running service, start it in its own terminal:

```bash
ollama serve
```

In another Ubuntu terminal, change into the PixelPilot repository's `bot` directory and start the WebRTC agent:

```bash
uv run bot.py
```

The matching branch listens on `0.0.0.0:7860`. In Windows PowerShell, test both paths:

```powershell
Invoke-RestMethod 'http://127.0.0.1:7860/status'
Invoke-RestMethod "http://${laptopIp}:7860/status"
```

In the **Quest browser**, enter `http://<laptop-IP>:7860/status`, replacing the placeholder with the laptop's address. Keep the `http://` prefix. If the browser upgrades this local address to HTTPS and reports an SSL/secure-connection error, use its option to continue over HTTP for this page. The development server does not serve HTTPS on this port; globally disabling browser protection is unnecessary.

The page should show `"status": "ready"`. This confirms HTTP reachability and the server's available transport. It does **not** prove SDP/ICE completion, model readiness, microphone input, or audible replies. Next test the Unity APK with **Quest to Laptop (LAN)** and this laptop address, and verify the green connection state plus an actual conversation. See [the voice setup guide](Pipecat-Voice-Setup.md) for current launcher controls and build settings.

On 2026-11-03, the mirrored setup was checked from Windows through localhost and the laptop LAN address, and a user confirmed `/status` from a physical Quest. Full Quest voice was not verified by that network check.

## Changed addresses and rollback

A router DHCP reservation for each device keeps these addresses stable. If the laptop or Quest IP changes, rerun the firewall helper with both current addresses. If the laptop address changes, also update the Unity connection destination. Network client isolation or router guest-network rules can still prevent communication.

Preview removal, then remove the two rules from an Administrator PowerShell:

```powershell
.\Tools\VoiceSetup\Set-QuestLanFirewall.ps1 -Remove -WhatIf
.\Tools\VoiceSetup\Set-QuestLanFirewall.ps1 -Remove
```

Removal leaves WSL networking enabled. To revert that separately, restore the `.wslconfig` backup or remove just the keys added in step 1, preserving unrelated settings. Save WSL work, stop services, and restart WSL again to apply the change.
