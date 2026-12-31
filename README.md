# SalaStream

**Internet down? Movie night goes on.**

Tired of copying movies to a flash drive every time the internet goes out? Leave them on your Windows PC or its external drive. SalaStream helps you set up Jellyfin so you can choose what to watch from the couch.

**Windows x64 · 0.2.0 alpha · By Jay Amiel Ajoc**

## Get started

1. Before an outage, install [Jellyfin on your TV](https://jellyfin.org/clients/). Connect it to the same home network as your PC.
2. [Download SalaStream-Setup.exe](https://github.com/geeameal/SalaStream/releases/download/v0.2.0-alpha/SalaStream-Setup.exe) and open it on Windows. This is an unsigned preview. Check the [release page](https://github.com/geeameal/SalaStream/releases) for the SHA-256 checksum.
3. Approve installation of Jellyfin if needed. Create your account or sign in to your existing Windows Jellyfin server. Choose a movie folder to scan. Existing users can select **Add a media folder** after signing in.
4. In Jellyfin on the TV, select your PC or type the address shown. Choose **Use Quick Connect** and enter the TV code on your PC. This shares your signed-in account. For a shared TV, create a separate non-admin user in Jellyfin and sign in on the TV with those credentials instead.

Test one film before an outage. Keep your Wi-Fi router powered, PC awake, Jellyfin running and drive connected. To test offline use, disconnect only the internet uplink and reopen the TV app. Some TV platforms need internet at launch. Initial downloads and online artwork need internet. No movies are included.

## Keeping SalaStream updated

If you have 0.1, run the new installer once over your existing copy. Open SalaStream to check for future updates automatically or choose **Check for updates**. Choose **Yes** to download and install, then reopen SalaStream. Jellyfin can keep running. Internet outages do not block local use.

This preview trusts GitHub over HTTPS. It checks the release location and SHA-256 digest from GitHub before starting setup. There is no separate publisher signature. Only update from a trusted release. No background service is installed.

For maintainers, publish increasing three-part versions (vX.Y.Z-alpha or vX.Y.Z, bump the number for stable). Update the project, installer, README and preview workflow together. To require an upgrade, include a separate line such as `Minimum-Version: 0.2.1` in the latest release notes and carry it forward. Older clients that receive the requirement close SalaStream on refusal. This is an online prompt, not an offline lockout.

## What changes on your PC?

- Uses Windows Package Manager to install Jellyfin.Server on a fresh PC. Existing installations keep their libraries and passwords. Jellyfin upgrades are managed separately. Supports the registered tray installation on port 8096 under your Windows account.
- Sends sign-in details to the local server. No password files or telemetry. Adding an existing library name with the same media type adds a folder to it. Check which users can see that library.
- Optional sign-in startup uses the current user's Run key. Disable it in Windows Startup Apps. Avoid enabling two startup entries.
- If requested, creates a Windows Firewall rule named **SalaStream home TV** for local subnet access on Private networks. No router port forwarding. Remove that rule in Windows Defender Firewall if no longer needed.
- Removing SalaStream leaves Jellyfin, its startup entry, firewall settings and your files in place. Manage Jellyfin separately through Windows Installed apps.

## Troubleshooting

- **Server offline** — Right-click the Jellyfin tray icon and choose Start Jellyfin. Check free space on the server data drive and review Show Logs.
- **TV timeout** — Check both devices are off guest Wi-Fi. Try the displayed Wi-Fi address in a phone browser. Use the home network button only on a trusted Private network.
- **No movies** — Check drive letters and run Scan All Libraries in Jellyfin. Keep real-time monitoring enabled. Use filenames like Movie Title (2025).mp4.
- **Unsupported server** — Back up the server and follow the [Jellyfin Windows upgrade instructions](https://jellyfin.org/docs/general/installation/windows/).
- **Forgot password** — Open Jellyfin in your PC browser and follow Forgot Password. Keep reset codes private.

## Development

Build on Windows using .NET 10 SDK and Inno Setup 6. Run the commands below in PowerShell with ISCC on PATH.

```powershell
dotnet publish SalaStream.csproj -c Release -r win-x64 --self-contained true -o publish
Start-Process .\publish\SalaStream.exe -ArgumentList '--check' -Wait -PassThru
ISCC setup.iss
```

CI uses a simulated Jellyfin API for account setup, existing account protection, duplicate folders and pairing. It also installs the package silently. Test real Windows installations, sign-in startup, TV pairing and offline playback before a stable release. Advanced transcoding, parental controls and remote access are managed separately in Jellyfin.

MIT license for SalaStream. Independent project powered by [Jellyfin](https://jellyfin.org/), installed separately under its own license.
