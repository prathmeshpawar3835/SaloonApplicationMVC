# Creates the database if needed and applies Database/schema.sql (safe to run again).
# Usage:  .\Database\apply-schema.ps1 -Server ".\SQLEXPRESS" -Database "SalonMitraDev"
param([string]$Server = ".\SQLEXPRESS", [string]$Database = "SalonMitra")
$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($Database) -or $Database.Length -gt 128 -or $Database -match '\p{Cc}') {
    throw "Supply a SQL Server database name of 1 to 128 characters without control characters."
}
$databaseLiteral = $Database.Replace("'", "''")
$databaseIdentifier = $Database.Replace("]", "]]")
sqlcmd -S $Server -E -b -x -Q "IF DB_ID(N'$databaseLiteral') IS NULL CREATE DATABASE [$databaseIdentifier]"
if ($LASTEXITCODE -ne 0) { throw "Database creation or lookup failed for '$Database'." }
sqlcmd -S $Server -E -d $Database -b -I -i (Join-Path $PSScriptRoot "schema.sql")
if ($LASTEXITCODE -ne 0) { throw "Schema application failed for '$Database'." }
Write-Host "Schema applied to $Database on $Server."
