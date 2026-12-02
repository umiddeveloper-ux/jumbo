# Puts the Click settings (service id, merchant id, merchant user id, secret key) on the PRODUCTION server. The OWNER runs this by hand: the secret key
# is typed here (hidden), goes to the server over ssh and is never printed, never written in the repository and never seen by anybody else (not by Claude either).
#   .\tools\set-click.ps1
# Asks: service id, merchant id, merchant user id (from merchant.click.uz), secret key (hidden).
# Then on the server: backs up .env and docker-compose.prod.yml, adds the Click lines to the api service once, writes the CLICK_* values to .env,
# recreates the api container (a plain "up -d" does not re-read .env) and runs two checks against the Shop API:
#   - a call with a WRONG signature must answer -1 (nobody gets in without the key);
#   - a call with the RIGHT signature for an order that does not exist must answer -5 (the signature and the service id are accepted).
#     -1 here means the service id or the secret key is wrong.
# The URL to give Click for Prepare and for Complete is the same: https://jumbo.uz/api/click (the action field tells which call it is).
$ErrorActionPreference = 'Stop'
$key = Join-Path $HOME '.ssh\jumbo_deploy'
$server = 'ubuntu@46.8.195.183'

$service = (Read-Host 'Service id (service_id)').Trim()
$merchant = (Read-Host 'Merchant id (merchant_id)').Trim()
$user = (Read-Host 'Merchant user id (merchant_user_id) [empty = not needed yet]').Trim()
$secure = Read-Host 'Secret key (secret_key), hidden' -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
$secret = [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr)
[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)

foreach ($v in @($service, $merchant, $secret)) {
    if ([string]::IsNullOrWhiteSpace($v) -or $v -match "['`"\$\s\\]") { throw 'A value is empty or has a space, quote, $ or backslash: check what you typed.' }
}
if ($user -match "['`"\$\s\\]") { throw 'The merchant user id has a space, quote, $ or backslash: check what you typed.' }
if ($service -notmatch '^\d+$' -or $merchant -notmatch '^\d+$') { Write-Host 'Note: service_id and merchant_id are normally numbers; check them if the test below fails.' -ForegroundColor Yellow }

$remote = @'
set -e -o pipefail
umask 077
. /tmp/click.env
rm -f /tmp/click.env
cd /opt/littlepolyglot/deploy
stamp=$(date +%Y%m%d-%H%M)
cp .env ~/env.before-click-$stamp
cp docker-compose.prod.yml ~/compose.before-click-$stamp.yml

if ! grep -q 'Click__ServiceId' docker-compose.prod.yml; then
  sed -i '/Telegram__SiteUrl:/a\      Click__ServiceId: "${CLICK_SERVICE_ID:-}"\n      Click__MerchantId: "${CLICK_MERCHANT_ID:-}"\n      Click__MerchantUserId: "${CLICK_MERCHANT_USER_ID:-}"\n      Click__SecretKey: "${CLICK_SECRET_KEY:-}"' docker-compose.prod.yml
  echo "compose: Click lines added"
else
  echo "compose: Click lines already there"
fi

for k in CLICK_SERVICE_ID CLICK_MERCHANT_ID CLICK_MERCHANT_USER_ID CLICK_SECRET_KEY; do sed -i "/^$k=/d" .env; done
printf "CLICK_SERVICE_ID='%s'\nCLICK_MERCHANT_ID='%s'\nCLICK_MERCHANT_USER_ID='%s'\nCLICK_SECRET_KEY='%s'\n" "$CK_SERVICE" "$CK_MERCHANT" "$CK_USER" "$CK_SECRET" >> .env
chmod 600 .env

docker compose -f docker-compose.prod.yml config -q && echo "compose: file is valid"
docker compose -f docker-compose.prod.yml up -d --no-deps --force-recreate api < /dev/null 2>&1 | tail -2

for i in $(seq 1 40); do
  code=$(curl -s -o /dev/null -w '%{http_code}' -H 'Host: jumbo.uz' http://127.0.0.1:8080/api/placement/block/A1 || true)
  [ "$code" = 200 ] && break
  sleep 3
done
echo "api answers: $code"

call() {  # $1 = signature
  curl -s -X POST -H 'Host: jumbo.uz' http://127.0.0.1:8080/api/click \
    --data-urlencode "click_trans_id=1" --data-urlencode "service_id=$CK_SERVICE" --data-urlencode "click_paydoc_id=1" \
    --data-urlencode "merchant_trans_id=999999999" --data-urlencode "amount=1000.00" --data-urlencode "action=0" --data-urlencode "error=0" \
    --data-urlencode "error_note=" --data-urlencode "sign_time=2026-01-01 00:00:00" --data-urlencode "sign_string=$1" | grep -o '"error":-\?[0-9]*' | head -1
}
good=$(printf '%s' "1${CK_SERVICE}${CK_SECRET}9999999991000.000""2026-01-01 00:00:00" | md5sum | cut -d' ' -f1)
echo "wrong signature: $(call 00000000000000000000000000000000)   (must be -1)"
echo "right signature: $(call "$good")   (must be -5)"
'@

$tmp = Join-Path $env:TEMP ('click-' + [guid]::NewGuid().ToString('N') + '.env')
try {
    $envText = "CK_SERVICE='$service'`nCK_MERCHANT='$merchant'`nCK_USER='$user'`nCK_SECRET='$secret'`n"
    [IO.File]::WriteAllText($tmp, $envText, (New-Object Text.UTF8Encoding($false)))
    Write-Host 'Sending the settings to the server...' -ForegroundColor Cyan
    scp -i $key -o BatchMode=yes $tmp "${server}:/tmp/click.env"
    if ($LASTEXITCODE -ne 0) { throw 'scp failed' }
}
finally {
    Remove-Item $tmp -Force -ErrorAction SilentlyContinue
    $secret = $null
}

# the script goes as base64 (see deploy-api.ps1: stdin text would carry a byte-order mark)
$b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($remote -replace "`r`n", "`n")))
ssh -i $key -o BatchMode=yes $server "echo $b64 | base64 -d | bash"
if ($LASTEXITCODE -ne 0) { throw 'Applying on the server failed (the backups ~/env.before-click-* and ~/compose.before-click-*.yml are there).' }
Write-Host 'Done. If the right-signature check is not -5, the service id or the secret key is wrong.' -ForegroundColor Green
