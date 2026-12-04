# Puts the confirmed Russian and Uzbek texts (made by  node tools/apply-translations.mjs , file .local-test/translations.sql) into the PRODUCTION database.
# Only the TEXT of the words (table words: word_name, first_symbol, example; languages 1, 2, 3, 5) changes, in place: the rows keep their ids, so the progress of
# the learners stays. Turkish is not touched. A copy of the database is made first, on the server.
# Run in PowerShell from anywhere:  .\tools\apply-translations.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sql = Join-Path $root '.local-test\translations.sql'
if (-not (Test-Path $sql)) { throw "No file ${sql}: run  node tools/apply-translations.mjs  first" }
$key = Join-Path $HOME '.ssh\jumbo_deploy'
$server = 'ubuntu@46.8.195.183'

Write-Host 'Uploading the texts...' -ForegroundColor Cyan
scp -i $key -o BatchMode=yes $sql "${server}:/tmp/translations.sql"
if ($LASTEXITCODE -ne 0) { throw 'scp failed' }

$remote = @'
set -e
echo "Backup of the database..."
/opt/littlepolyglot/deploy/ops/backup-db.sh < /dev/null
echo "Applying..."
docker exec -i jumbo-postgres psql -U littlepolyglot -d littlepolyglot -v ON_ERROR_STOP=1 < /tmp/translations.sql | sort | uniq -c
docker exec jumbo-postgres psql -U littlepolyglot -d littlepolyglot -At -c "select language_id, word_name, example from words where word_number = 1 order by language_id"
rm -f /tmp/translations.sql
'@
# the script goes as base64 (piping text puts a byte-order mark in front of it; a command that reads stdin would also eat the rest of the script)
$b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($remote -replace "`r`n", "`n")))
ssh -i $key -o BatchMode=yes $server "echo $b64 | base64 -d | bash"
if ($LASTEXITCODE -ne 0) { throw 'applying on the server failed' }
Write-Host 'Done: the Russian and Uzbek texts are in the database (the site and the app show them after the next load).' -ForegroundColor Green
