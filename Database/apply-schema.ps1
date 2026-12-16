# Creates the database if needed and applies Database/schema.sql (safe to run again).
# Usage:  .\Database\apply-schema.ps1 -Server ".\SQLEXPRESS" -Database "SalonMitraDev"
param([string]$Server = ".\SQLEXPRESS", [string]$Database = "SalonMitra")
$ErrorActionPreference = "Stop"
sqlcmd -S $Server -E -Q "IF DB_ID(N'$Database') IS NULL CREATE DATABASE [$Database]"
sqlcmd -S $Server -E -d $Database -b -i (Join-Path $PSScriptRoot "schema.sql")
Write-Host "Schema applied to $Database on $Server."
