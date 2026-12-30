# README için sayfaların masaüstü (1280), tablet (768) ve telefon (375) ekran görüntülerini docs\images klasörüne alır.
# Sayfaların çoğu giriş istediği için görüntüleri ResponsiveTestleri alıyor: testler uygulamayı örnek veriyle
# kendisi başlatıyor, giriş yapıyor ve E2E_EKRAN_KLASORU verilirse her ekranı kaydediyor. Bu script testleri
# çalıştırıp README'de kullanılan görüntüleri kopyalar. Önceden bir uygulama başlatmak gerekmez.
#
# Çalıştırma (repo kök klasöründe):
#   powershell -ExecutionPolicy Bypass -File tools\ekran-goruntuleri.ps1

$ErrorActionPreference = "Stop"

$root   = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root "docs\images"
$tmpDir = Join-Path ([IO.Path]::GetTempPath()) "kutuphane-ekran"

if (Test-Path $tmpDir) { Remove-Item -Recurse -Force $tmpDir }

$env:E2E_EKRAN_KLASORU = $tmpDir
try {
    dotnet test (Join-Path $root "KutuphaneOdunc.E2ETests") --filter "FullyQualifiedName~ResponsiveTestleri"
    if ($LASTEXITCODE -ne 0) { throw "Testler başarısız oldu, ekran görüntüleri güncellenmedi." }
}
finally {
    Remove-Item Env:E2E_EKRAN_KLASORU
}

# Testteki ekran adı -> docs\images'taki dosya adı
$pages = [ordered]@{
    "kitaplar-siralama" = "kitaplar"
    "benzer-kitaplar"   = "kitap-detay"
    "odunc-kayitlari"   = "odunc-kayitlarim"
    "odunc-yonetimi"    = "odunc-yonetimi"
    "katalog-yonetimi"  = "katalog-yonetimi"
}
$sizes = [ordered]@{ "1280" = "masaustu"; "768" = "tablet"; "375" = "telefon" }

New-Item -ItemType Directory -Force -Path $outDir | Out-Null
foreach ($page in $pages.Keys) {
    foreach ($size in $sizes.Keys) {
        $target = Join-Path $outDir "$($pages[$page])-$($sizes[$size]).png"
        Copy-Item (Join-Path $tmpDir "50-$page-$size.png") $target -Force
        Write-Host $target
    }
}

Remove-Item -Recurse -Force $tmpDir
Write-Host "Bitti: $outDir"
