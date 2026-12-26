using System.Text;

namespace EzLAN;

public static class ShareService
{
    // ------------------------------------------------------------------
    // PowerShell building blocks. Each prints lines like:
    //   OK|description
    //   WARN|description|error message
    //   RESULT|value
    // ------------------------------------------------------------------

    const string Header = """
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
function Step([string]$name, [scriptblock]$code) {
    try { & $code | Out-Null; Write-Output "OK|$name" }
    catch { Write-Output ("WARN|" + $name + "|" + (($_.Exception.Message) -replace '\r?\n', ' ')) }
}
""";

    const string PrepareBody = """
Step 'Network set to Private' {
    Get-NetConnectionProfile | Where-Object { $_.NetworkCategory -eq 'Public' } | ForEach-Object {
        Set-NetConnectionProfile -InterfaceIndex $_.InterfaceIndex -NetworkCategory Private
    }
}
Step 'Firewall: network discovery and file sharing rules enabled' {
    Get-NetFirewallRule -Group '@FirewallAPI.dll,-32752' | Enable-NetFirewallRule
    Get-NetFirewallRule -Group '@FirewallAPI.dll,-28502' | Enable-NetFirewallRule
}
Step 'Firewall: SMB ports opened' {
    Get-NetFirewallRule -DisplayName 'EzLAN SMB TCP' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    New-NetFirewallRule -DisplayName 'EzLAN SMB TCP' -Direction Inbound -Protocol TCP -LocalPort 445,139 -Action Allow -Profile Private,Domain
    Get-NetFirewallRule -DisplayName 'EzLAN NetBIOS UDP' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    New-NetFirewallRule -DisplayName 'EzLAN NetBIOS UDP' -Direction Inbound -Protocol UDP -LocalPort 137,138 -Action Allow -Profile Private,Domain
}
Step 'Discovery and sharing services started' {
    foreach ($svc in 'FDResPub','SSDPSRV','upnphost','fdPHost','Dnscache','LanmanServer','LanmanWorkstation') {
        $s = Get-Service -Name $svc -ErrorAction SilentlyContinue
        if ($null -eq $s) { continue }
        try { if ($s.StartType -ne 'Automatic') { Set-Service -Name $svc -StartupType Automatic } } catch { }
        try { if ($s.Status -ne 'Running') { Start-Service -Name $svc } } catch { }
    }
}
Step 'SMB enabled and account-based sharing on' {
    Set-SmbServerConfiguration -EnableSMB2Protocol $true -Force
    New-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\Lsa' -Name 'forceguest' -Value 0 -PropertyType DWord -Force | Out-Null
}
""";

    const string AccountBody = """
Step 'Shared access account ready' {
    $pw = ConvertTo-SecureString '__PASSWORD__' -AsPlainText -Force
    $u = Get-LocalUser -Name '__USER__' -ErrorAction SilentlyContinue
    if (-not $u) {
        New-LocalUser -Name '__USER__' -Password $pw -PasswordNeverExpires -UserMayNotChangePassword -AccountNeverExpires -Description 'EzLAN network access account' | Out-Null
    } else {
        Set-LocalUser -Name '__USER__' -Password $pw -PasswordNeverExpires $true
        Enable-LocalUser -Name '__USER__'
    }
    Get-LocalGroup -SID 'S-1-5-32-545' | Add-LocalGroupMember -Member '__USER__' -ErrorAction SilentlyContinue
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\SpecialAccounts\UserList'
    if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
    New-ItemProperty -Path $key -Name '__USER__' -Value 0 -PropertyType DWord -Force | Out-Null
}
""";

    const string ShareBody = """
$path = '__PATH__'
$base = '__SHARE__'
$user = '__USER__'
$script:result = ''
Step 'Read and write permission given to the shared account' {
    if (-not (Test-Path -LiteralPath $path -PathType Container)) { throw "Folder not found: $path" }
    & icacls.exe $path /grant "${user}:(OI)(CI)M" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls failed with code $LASTEXITCODE" }
}
Step 'Folder shared on the network' {
    $name = $base
    $n = 2
    while ($true) {
        $existing = Get-SmbShare -Name $name -ErrorAction SilentlyContinue
        if ($null -eq $existing) { break }
        if ($existing.Description -eq 'EzLAN' -and $existing.Path.TrimEnd('\') -ieq $path.TrimEnd('\')) {
            Remove-SmbShare -Name $name -Force
            break
        }
        $name = "${base}_$n"
        $n++
    }
    New-SmbShare -Name $name -Path $path -Description 'EzLAN' -FullAccess "$env:COMPUTERNAME\$user" -CachingMode None
    $script:result = $name
}
Write-Output ("RESULT|" + $script:result)
""";

    const string StopBody = """
Step 'Sharing stopped' {
    $s = Get-SmbShare -Name '__NAME__'
    if ($s.Description -ne 'EzLAN') { throw 'This share was not created by EzLAN.' }
    Remove-SmbShare -Name '__NAME__' -Force
}
""";

    // ------------------------------------------------------------------
    // Public methods
    // ------------------------------------------------------------------

    // Used by "Find Folders": same PC setup, nothing is shared.
    public static async Task PrepareNetworkAsync(Action<string> log)
    {
        log("Preparing this PC for the network...");
        string script = string.Join("\n", Header, PrepareBody);
        var res = await Task.Run(() => Shell.RunPowerShell(script));
        Report(res, log, out _);
    }

    // Used by "Share". Returns the share name, or null if it failed.
    public static async Task<string> ShareFolderAsync(string folder, Action<string> log)
    {
        folder = folder.Trim();
        if (folder.Length > 3) folder = folder.TrimEnd('\\');

        if (!Directory.Exists(folder))
        {
            log("Folder not found: " + folder);
            return null;
        }

        string shareName = MakeShareName(folder);

        string script = string.Join("\n", Header, PrepareBody, AccountBody, ShareBody)
            .Replace("__PATH__", Q(folder))
            .Replace("__SHARE__", Q(shareName))
            .Replace("__USER__", Config.ShareUser)
            .Replace("__PASSWORD__", Q(Config.SharePassword));

        log("Setting up this PC and sharing the folder (a few seconds)...");
        var res = await Task.Run(() => Shell.RunPowerShell(script));
        Report(res, log, out string result);
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    // Lists only the shares that EzLAN created on this PC.
    public static async Task<List<ShareEntry>> GetMySharesAsync()
    {
        const string script =
            "$ErrorActionPreference = 'SilentlyContinue'\n" +
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8\n" +
            "Get-SmbShare | Where-Object { $_.Description -eq 'EzLAN' } | ForEach-Object { Write-Output ('SHARE|' + $_.Name + '|' + $_.Path) }\n";

        var res = await Task.Run(() => Shell.RunPowerShell(script));
        var list = new List<ShareEntry>();
        foreach (var raw in res.Output.Split('\n'))
        {
            var p = raw.Trim().Split('|');
            if (p.Length >= 3 && p[0] == "SHARE")
                list.Add(new ShareEntry { Name = p[1], FolderPath = p[2] });
        }
        return list;
    }

    public static async Task StopSharingAsync(string shareName, Action<string> log)
    {
        string script = string.Join("\n", Header, StopBody).Replace("__NAME__", Q(shareName));
        var res = await Task.Run(() => Shell.RunPowerShell(script));
        Report(res, log, out _);
    }

    // Saves the shared login for that PC so Windows never asks for a password.
    public static Task ConnectAsync(RemoteShare r, Action<string> log)
    {
        return Task.Run(() =>
        {
            Shell.Run("net", "use", @"\\" + r.Ip, "/delete", "/y");
            Shell.Run("cmdkey", "/delete:" + r.Ip);
            var add = Shell.Run("cmdkey",
                "/add:" + r.Ip,
                "/user:" + r.Host + "\\" + Config.ShareUser,
                "/pass:" + Config.SharePassword);

            if (add.ExitCode == 0)
                log("Connected to " + r.Host + " (" + r.Ip + ").");
            else
                log("Could not save the login: " + (add.Output + add.Error).Trim());
        });
    }

    // Maps the folder to the highest free drive letter. Returns e.g. "Z:" or null.
    public static async Task<string> MapDriveAsync(RemoteShare r, Action<string> log)
    {
        await ConnectAsync(r, log);

        return await Task.Run(() =>
        {
            var used = DriveInfo.GetDrives().Select(d => char.ToUpper(d.Name[0])).ToHashSet();
            char letter = '\0';
            for (char c = 'Z'; c >= 'D'; c--)
            {
                if (!used.Contains(c)) { letter = c; break; }
            }

            if (letter == '\0')
            {
                log("No free drive letter is available.");
                return null;
            }

            string drive = letter + ":";
            var res = Shell.Run("net", "use", drive,
                @"\\" + r.Ip + "\\" + r.Share,
                Config.SharePassword,
                "/user:" + r.Host + "\\" + Config.ShareUser,
                "/persistent:yes");

            if (res.ExitCode == 0)
            {
                log("Mapped " + drive + " to \\\\" + r.Host + "\\" + r.Share);
                return drive;
            }

            log("Could not map the drive: " + (res.Error + res.Output).Trim());
            return null;
        });
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    // Escapes a value for use inside PowerShell single quotes.
    static string Q(string s)
    {
        return s.Replace("'", "''");
    }

    static string MakeShareName(string folder)
    {
        string name = Path.GetFileName(folder.TrimEnd('\\'));
        if (string.IsNullOrWhiteSpace(name))
            name = "Drive_" + folder.Substring(0, 1).ToUpper();   // drive root like D:\

        const string bad = "\\/:*?\"<>|$[];=,+%";
        var sb = new StringBuilder();
        foreach (char c in name)
            sb.Append(bad.IndexOf(c) >= 0 ? '_' : c);

        name = sb.ToString().Trim().TrimEnd('.');
        if (name.Length > 60) name = name.Substring(0, 60).Trim();
        return name.Length == 0 ? "SharedFolder" : name;
    }

    static string Get(string[] parts, int index)
    {
        return index < parts.Length ? parts[index] : "";
    }

    static void Report(ShellResult res, Action<string> log, out string result)
    {
        result = null;
        foreach (var raw in res.Output.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var parts = line.Split('|');

            switch (parts[0])
            {
                case "OK":
                    log("  OK    " + Get(parts, 1));
                    break;
                case "WARN":
                    log("  WARN  " + Get(parts, 1) + " (" + Get(parts, 2) + ")");
                    break;
                case "RESULT":
                    result = Get(parts, 1);
                    break;
                default:
                    log("  " + line);
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(res.Error))
            log("  PowerShell said: " + res.Error.Trim());
    }
}
