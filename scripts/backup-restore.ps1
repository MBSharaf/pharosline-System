<#
.SYNOPSIS
    PHAROSLINE Dashboards — Zero-Cost ($0) Encrypted Backup, Restore & Integrity Drill Tool.
.DESCRIPTION
    Creates tamper-evident authenticated encrypted backups (PBKDF2-HMAC-SHA256 210k iterations +
    AES-256-CBC + HMAC-SHA256 Encrypt-then-MAC) of the SQLite database (via safe online SQLite
    backup API), ASP.NET DataProtection keyring, and Fawzy RAG knowledge folder.
.EXAMPLE
    .\scripts\backup-restore.ps1 -Mode Backup -Passphrase "YourStrongBackupPassword!"
    .\scripts\backup-restore.ps1 -Mode Restore -BackupFile ".secrets\backups\pharos-backup-20261217.enc" -RestoreDir ".\restore-check" -Passphrase "YourStrongBackupPassword!"
    .\scripts\backup-restore.ps1 -Mode Drill -Passphrase "DrillPass!2026#"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Backup', 'Restore', 'Drill')]
    [string]$Mode,

    [Parameter(Mandatory = $false)]
    [string]$Passphrase,

    [Parameter(Mandatory = $false)]
    [string]$BackupFile,

    [Parameter(Mandatory = $false)]
    [string]$RestoreDir,

    [Parameter(Mandatory = $false)]
    [string]$WorkspaceRoot = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($WorkspaceRoot)) {
    $scriptDir = if (-not [string]::IsNullOrWhiteSpace($PSScriptRoot)) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
    $WorkspaceRoot = (Resolve-Path (Join-Path $scriptDir '..')).Path
}

if ([string]::IsNullOrWhiteSpace($Passphrase)) {
    $Passphrase = $env:PHAROS_BACKUP_PASSPHRASE
}
if ([string]::IsNullOrWhiteSpace($Passphrase) -or $Passphrase.Length -lt 12) {
    throw 'Passphrase must be at least 12 characters (pass -Passphrase or set $env:PHAROS_BACKUP_PASSPHRASE).'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

function Protect-FileAead {
    param([string]$InputPath, [string]$OutputPath, [string]$Secret)

    $plainBytes = [System.IO.File]::ReadAllBytes($InputPath)
    $salt = New-Object byte[] 16
    $iv = New-Object byte[] 16
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($salt)
    $rng.GetBytes($iv)
    $rng.Dispose()

    $kdf = New-Object System.Security.Cryptography.Rfc2898DeriveBytes(
        [System.Text.Encoding]::UTF8.GetBytes($Secret),
        $salt,
        210000,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256
    )
    $keyMaterial = $kdf.GetBytes(64)
    $kdf.Dispose()

    $encKey = $keyMaterial[0..31]
    $macKey = $keyMaterial[32..63]

    $aes = [System.Security.Cryptography.Aes]::Create()
    $aes.KeySize = 256
    $aes.Mode = [System.Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [System.Security.Cryptography.PaddingMode]::PKCS7
    $aes.Key = $encKey
    $aes.IV = $iv

    $ms = New-Object System.IO.MemoryStream
    $cs = New-Object System.Security.Cryptography.CryptoStream($ms, $aes.CreateEncryptor(), [System.Security.Cryptography.CryptoStreamMode]::Write)
    $cs.Write($plainBytes, 0, $plainBytes.Length)
    $cs.FlushFinalBlock()
    $cipherBytes = $ms.ToArray()
    $cs.Dispose()
    $ms.Dispose()
    $aes.Dispose()

    $magic = [System.Text.Encoding]::ASCII.GetBytes('PHAROSBK1')
    $bodyLen = $magic.Length + $salt.Length + $iv.Length + $cipherBytes.Length
    $authPayload = New-Object byte[] $bodyLen
    $offset = 0
    [Array]::Copy($magic, 0, $authPayload, $offset, $magic.Length); $offset += $magic.Length
    [Array]::Copy($salt, 0, $authPayload, $offset, $salt.Length); $offset += $salt.Length
    [Array]::Copy($iv, 0, $authPayload, $offset, $iv.Length); $offset += $iv.Length
    [Array]::Copy($cipherBytes, 0, $authPayload, $offset, $cipherBytes.Length)

    $hmac = New-Object System.Security.Cryptography.HMACSHA256 -ArgumentList (,$macKey)
    $tag = $hmac.ComputeHash($authPayload)
    $hmac.Dispose()

    $outStream = [System.IO.File]::Create($OutputPath)
    $outStream.Write($authPayload, 0, $authPayload.Length)
    $outStream.Write($tag, 0, $tag.Length)
    $outStream.Dispose()
}

function Unprotect-FileAead {
    param([string]$InputPath, [string]$OutputPath, [string]$Secret)

    $all = [System.IO.File]::ReadAllBytes($InputPath)
    if ($all.Length -lt 9 + 16 + 16 + 32 + 16) {
        throw 'Backup file is truncated or corrupt.'
    }

    $magic = [System.Text.Encoding]::ASCII.GetString($all, 0, 9)
    if ($magic -ne 'PHAROSBK1') {
        throw 'Invalid PHAROSLINE encrypted backup header.'
    }

    $payloadLen = $all.Length - 32
    $authPayload = New-Object byte[] $payloadLen
    $providedTag = New-Object byte[] 32
    [Array]::Copy($all, 0, $authPayload, 0, $payloadLen)
    [Array]::Copy($all, $payloadLen, $providedTag, 0, 32)

    $salt = New-Object byte[] 16
    $iv = New-Object byte[] 16
    [Array]::Copy($all, 9, $salt, 0, 16)
    [Array]::Copy($all, 25, $iv, 0, 16)

    $cipherLen = $payloadLen - 41
    $cipherBytes = New-Object byte[] $cipherLen
    [Array]::Copy($all, 41, $cipherBytes, 0, $cipherLen)

    $kdf = New-Object System.Security.Cryptography.Rfc2898DeriveBytes(
        [System.Text.Encoding]::UTF8.GetBytes($Secret),
        $salt,
        210000,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256
    )
    $keyMaterial = $kdf.GetBytes(64)
    $kdf.Dispose()

    $encKey = $keyMaterial[0..31]
    $macKey = $keyMaterial[32..63]

    $hmac = New-Object System.Security.Cryptography.HMACSHA256 -ArgumentList (,$macKey)
    $expectedTag = $hmac.ComputeHash($authPayload)
    $hmac.Dispose()

    $diff = 0
    for ($i = 0; $i -lt 32; $i++) {
        $diff = $diff -bor ($providedTag[$i] -bxor $expectedTag[$i])
    }
    if ($diff -ne 0) {
        throw 'AUTHENTICATION_FAILED: Wrong passphrase or backup file was tampered with.'
    }

    $aes = [System.Security.Cryptography.Aes]::Create()
    $aes.KeySize = 256
    $aes.Mode = [System.Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [System.Security.Cryptography.PaddingMode]::PKCS7
    $aes.Key = $encKey
    $aes.IV = $iv

    $ms = New-Object System.IO.MemoryStream
    $cs = New-Object System.Security.Cryptography.CryptoStream($ms, $aes.CreateDecryptor(), [System.Security.Cryptography.CryptoStreamMode]::Write)
    $cs.Write($cipherBytes, 0, $cipherBytes.Length)
    $cs.FlushFinalBlock()
    $plainBytes = $ms.ToArray()
    $cs.Dispose()
    $ms.Dispose()
    $aes.Dispose()

    [System.IO.File]::WriteAllBytes($OutputPath, $plainBytes)
}

function Invoke-OnlineSqliteBackup {
    param([string]$SourceDb, [string]$DestDb)
    $pyCode = @"
import sqlite3, sys
src = sqlite3.connect(sys.argv[1])
dst = sqlite3.connect(sys.argv[2])
with dst:
    src.backup(dst)
dst.close()
src.close()
"@
    python -c $pyCode $SourceDb $DestDb
    if ($LASTEXITCODE -ne 0) { throw 'SQLite online backup failed.' }
}

function Get-SqliteIntegrityReport {
    param([string]$DbPath)
    $pyCode = @"
import json, sqlite3, sys
con = sqlite3.connect(sys.argv[1])
cur = con.cursor()
integrity = cur.execute('PRAGMA integrity_check').fetchone()[0]
fk = cur.execute('PRAGMA foreign_key_check').fetchall()
counts = {}
for t in ['Workspaces', 'OwnerUsers', 'Leads', 'IcpVersions', 'MarketingSkills', 'SeasonalEvents', 'FawzyMemoryEntries']:
    try:
        counts[t] = cur.execute(f'SELECT COUNT(*) FROM "{t}"').fetchone()[0]
    except Exception:
        counts[t] = -1
con.close()
print(json.dumps({'integrity': integrity, 'fkViolations': len(fk), 'counts': counts}))
"@
    $json = python -c $pyCode $DbPath
    if ($LASTEXITCODE -ne 0) { throw 'SQLite integrity inspection failed.' }
    return ($json | ConvertFrom-Json)
}

function Invoke-PharosBackup {
    param([string]$OutFile, [string]$Secret)

    $secretsDir = Join-Path $WorkspaceRoot '.secrets'
    $dbPath = Join-Path $secretsDir 'pharos-dev.db'
    $keysDir = Join-Path $secretsDir 'dataprotection-keys'
    $knowledgeDir = Join-Path $WorkspaceRoot 'knowledge'

    if (-not (Test-Path $dbPath)) {
        throw "Database file not found at $dbPath"
    }

    $stageDir = Join-Path ([System.IO.Path]::GetTempPath()) ("pharos-bk-stage-" + [Guid]::NewGuid().ToString('N'))
    $zipPath = Join-Path ([System.IO.Path]::GetTempPath()) ("pharos-bk-" + [Guid]::NewGuid().ToString('N') + '.zip')
    New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

    try {
        # 1. Safe online SQLite backup
        $dbSnap = Join-Path $stageDir 'pharos-dev.db'
        Invoke-OnlineSqliteBackup -SourceDb $dbPath -DestDb $dbSnap

        # 2. Copy DataProtection KeyRing
        if (Test-Path $keysDir) {
            Copy-Item -Path $keysDir -Destination (Join-Path $stageDir 'dataprotection-keys') -Recurse -Force
        }

        # 3. Copy Fawzy RAG Knowledge Docs
        if (Test-Path $knowledgeDir) {
            Copy-Item -Path $knowledgeDir -Destination (Join-Path $stageDir 'knowledge') -Recurse -Force
        }

        # 4. Generate SHA-256 manifest
        $manifestFiles = @()
        Get-ChildItem -Path $stageDir -File -Recurse | ForEach-Object {
            $rel = $_.FullName.Substring($stageDir.Length + 1).Replace('\', '/')
            $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash
            $manifestFiles += [PSCustomObject]@{ path = $rel; sha256 = $hash; bytes = $_.Length }
        }
        $manifest = [PSCustomObject]@{
            formatVersion = '1.0'
            createdAtUtc = (Get-Date).ToUniversalTime().ToString('o')
            fileCount = $manifestFiles.Count
            files = $manifestFiles
        }
        $manifest | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $stageDir 'manifest.json') -Encoding UTF8

        # 5. Zip & Encrypt-then-MAC
        [System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
        $outDir = Split-Path -Parent $OutFile
        if (-not [string]::IsNullOrWhiteSpace($outDir)) {
            New-Item -ItemType Directory -Path $outDir -Force | Out-Null
        }
        Protect-FileAead -InputPath $zipPath -OutputPath $OutFile -Secret $Secret
        return [PSCustomObject]@{
            backupFile = $OutFile
            encryptedBytes = (Get-Item $OutFile).Length
            filesBackedUp = $manifestFiles.Count
        }
    }
    finally {
        if (Test-Path $stageDir) { Remove-Item -Path $stageDir -Recurse -Force -ErrorAction SilentlyContinue }
        if (Test-Path $zipPath) { Remove-Item -Path $zipPath -Force -ErrorAction SilentlyContinue }
    }
}

function Invoke-PharosRestore {
    param([string]$InFile, [string]$DestDir, [string]$Secret)

    if (-not (Test-Path $InFile)) {
        throw "Backup file not found: $InFile"
    }

    $zipPath = Join-Path ([System.IO.Path]::GetTempPath()) ("pharos-rst-" + [Guid]::NewGuid().ToString('N') + '.zip')
    try {
        Unprotect-FileAead -InputPath $InFile -OutputPath $zipPath -Secret $Secret
        if (Test-Path $DestDir) { Remove-Item -Path $DestDir -Recurse -Force }
        New-Item -ItemType Directory -Path $DestDir -Force | Out-Null
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $DestDir)

        # Verify every SHA-256 hash against manifest.json
        $manifestPath = Join-Path $DestDir 'manifest.json'
        if (-not (Test-Path $manifestPath)) { throw 'manifest.json missing from restored archive.' }
        $manifest = Get-Content -Path $manifestPath -Raw | ConvertFrom-Json

        $verifiedCount = 0
        foreach ($entry in $manifest.files) {
            $full = Join-Path $DestDir ($entry.path.Replace('/', '\'))
            if (-not (Test-Path $full)) { throw "Missing restored file: $($entry.path)" }
            $actualHash = (Get-FileHash -Path $full -Algorithm SHA256).Hash
            if ($actualHash -ne $entry.sha256) { throw "SHA-256 mismatch on $($entry.path)" }
            $verifiedCount++
        }

        $restoredDb = Join-Path $DestDir 'pharos-dev.db'
        $dbReport = Get-SqliteIntegrityReport -DbPath $restoredDb
        if ($dbReport.integrity -ne 'ok' -or $dbReport.fkViolations -ne 0) {
            throw "Restored SQLite integrity failed: $($dbReport | ConvertTo-Json -Compress)"
        }

        return [PSCustomObject]@{
            restoreDir = $DestDir
            checksumsVerified = $verifiedCount
            dbIntegrity = $dbReport.integrity
            fkViolations = $dbReport.fkViolations
            counts = $dbReport.counts
        }
    }
    finally {
        if (Test-Path $zipPath) { Remove-Item -Path $zipPath -Force -ErrorAction SilentlyContinue }
    }
}

switch ($Mode) {
    'Backup' {
        if ([string]::IsNullOrWhiteSpace($BackupFile)) {
            $stamp = (Get-Date).ToString('yyyyMMdd-HHmmss')
            $BackupFile = Join-Path $WorkspaceRoot ".secrets\backups\pharos-backup-$stamp.enc"
        }
        $res = Invoke-PharosBackup -OutFile $BackupFile -Secret $Passphrase
        $res | ConvertTo-Json -Depth 4
    }
    'Restore' {
        if ([string]::IsNullOrWhiteSpace($BackupFile) -or [string]::IsNullOrWhiteSpace($RestoreDir)) {
            throw 'Restore mode requires both -BackupFile and -RestoreDir.'
        }
        $res = Invoke-PharosRestore -InFile $BackupFile -DestDir $RestoreDir -Secret $Passphrase
        $res | ConvertTo-Json -Depth 4
    }
    'Drill' {
        $drillRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("pharos-drill-" + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $drillRoot -Force | Out-Null
        $encFile = Join-Path $drillRoot 'drill-backup.enc'
        $rstDir = Join-Path $drillRoot 'restored'
        try {
            $liveDb = Join-Path $WorkspaceRoot '.secrets\pharos-dev.db'
            $liveReport = Get-SqliteIntegrityReport -DbPath $liveDb

            $bk = Invoke-PharosBackup -OutFile $encFile -Secret $Passphrase

            # Negative test 1: Wrong passphrase MUST fail HMAC authentication!
            $wrongPassBlocked = $false
            try {
                Unprotect-FileAead -InputPath $encFile -OutputPath (Join-Path $drillRoot 'bad.zip') -Secret 'WrongPassphrase999!'
            }
            catch {
                $wrongPassBlocked = $_.Exception.Message -like '*AUTHENTICATION_FAILED*'
            }
            if (-not $wrongPassBlocked) { throw 'Wrong passphrase was not rejected!' }

            # Positive test: Full restore + SHA-256 + SQLite integrity + exact row counts match live DB!
            $rst = Invoke-PharosRestore -InFile $encFile -DestDir $rstDir -Secret $Passphrase

            $countsMatch = (($liveReport.counts | ConvertTo-Json -Compress) -eq ($rst.counts | ConvertTo-Json -Compress))
            if (-not $countsMatch) {
                throw "Row counts mismatch after restore! live=$($liveReport.counts | ConvertTo-Json -Compress) restored=$($rst.counts | ConvertTo-Json -Compress)"
            }

            [PSCustomObject]@{
                drillPassed = $true
                encryption = 'AES-256-CBC + HMAC-SHA256 (PBKDF2-SHA256 210,000 iter)'
                encryptedBytes = $bk.encryptedBytes
                filesBackedUp = $bk.filesBackedUp
                checksumsVerified = $rst.checksumsVerified
                wrongPassphraseRejected = $wrongPassBlocked
                dbIntegrity = $rst.dbIntegrity
                fkViolations = $rst.fkViolations
                rowCountsExactMatch = $countsMatch
                counts = $rst.counts
            } | ConvertTo-Json -Depth 5
        }
        finally {
            if (Test-Path $drillRoot) { Remove-Item -Path $drillRoot -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
}
