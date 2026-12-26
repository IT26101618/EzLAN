# EzLAN

**EzLAN** is a lightweight Windows 10 and Windows 11 app that lets you share folders between PCs on the same home Wi-Fi or network in one click, with no password prompts or manual network setup.

## Download

Download `EzLAN.exe` from the [Releases](https://github.com/IT26101618/EzLAN/releases) page and copy it to every PC you want to share folders between. No installation is needed.

---

## How to Use

Make sure both PCs are connected to the same home Wi-Fi or router.

### PC 1 — Share a folder
1. Double-click `EzLAN.exe` and click **Yes** on the administrator prompt.
2. Click **Select Folder** and pick (or create) the folder you want to share.
3. Click **Share** and wait until the log says **Done**.

### PC 2 — Open the shared folder
1. Double-click `EzLAN.exe` and click **Yes** on the administrator prompt.
2. Click **Find Folders**.
3. Pick the folder from PC 1 in the list and click **Open** (opens in File Explorer) or **Map as Drive** (adds it as a drive letter).

Both PCs can share and open folders at the same time.

---

## Notes
- **Home networks only:** Anyone on the same network using this release can read and write shared folders. Do not click **Share** on public or office Wi-Fi, and click **Stop Sharing** when you are done.
- **Building from source:** Open `Config.cs` and change `SharePassword` to your own password (the same on all your PCs) before building with .NET 8 (`dotnet build -c Release`).
