<p align="center"><img src="icon.png" width="96" alt="CheckPlease ModKit"></p>

# CheckPlease ModKit

**Check Please!** için [BepInEx 6 (IL2CPP)](https://github.com/BepInEx/BepInEx) tabanlı mod kütüphanesi. İki yolla mod yapabilirsin:

- **Kodsuz:** Bir `mod.json` dosyası yaz. Yeni yemek, yeni upgrade, denge ve stat değişiklikleri ekle. → [`docs/MODDING_JSON.md`](docs/MODDING_JSON.md)
- **C# ile:** Olaylara bağlan, oyunun değerlerini değiştir, içerik ekle, oynanışa müdahale et. → [`docs/MODDING_CSHARP.md`](docs/MODDING_CSHARP.md)

> **Check Please!** tam sürümü (Unity 6000.5, IL2CPP) için yazıldı ve denendi. Demo (Mono, BepInEx 5) için ModKit 0.1.0'ı kullan.
> Resmî bir proje değildir; oyunun yapımcılarıyla bağlantısı yoktur.

## Kurulum (oyuncu)

1. [BepInEx 6 bleeding edge](https://builds.bepinex.dev/projects/bepinex_be) sayfasından **Unity (IL2CPP) Windows x64** paketini indir ve oyunun klasörüne çıkar (`CheckPlease.exe`'nin yanına). Oyunu bir kez aç-kapat; `BepInEx\interop\` klasörü oluşmalı.
   - Steam'de: oyuna sağ tık → Yönet → *Yerel dosyalara göz at*.
   - BepInEx interop DLL'lerini bu oyunun metadata sürümü için üretemezse, MelonLoader'ın ürettiği `Il2CppAssemblies` DLL'lerini `BepInEx\interop\` içine kopyala ve `BepInEx\config\BepInEx.cfg` içinde `UpdateInteropAssemblies = false` yap. Aşağıdaki "Bilinen sorunlar" bölümüne bak.
2. [Releases](../../releases) sayfasından `CheckPlease.ModKit-vX.Y.Z.zip` dosyasını indir ve **oyun klasörüne** çıkar. `BepInEx\plugins\CheckPlease.ModKit\` oluşmalı.
3. Modları `BepInEx\plugins\` altına koy. Oyunu aç.
4. Çalıştığını `BepInEx\LogOutput.log` dosyasında `CheckPlease ModKit ... loaded` satırından anla.

## İlk modun (5 dakika, kodsuz)

`BepInEx\plugins\BenimModum\mod.json` oluştur:

```json
{
  "name": "Benim Modum",
  "balance": { "tipHappiest": { "scale": 2 } },
  "stats": [ { "stat": "MoveSpeed", "mult": 1.2 } ]
}
```

Oyunu aç: mutlu müşteri iki kat bahşiş verir, garson %20 hızlı yürür. Yeni yemek ve upgrade eklemek için [`docs/MODDING_JSON.md`](docs/MODDING_JSON.md) ve [`Samples/JsonMod`](Samples/JsonMod) klasörüne bak.

## Geliştirici (kaynaktan derleme)

Gerekenler: .NET SDK (6 veya üstü), oyunun kurulu olması, oyun klasörüne BepInEx 6 IL2CPP kurulumu ve oluşmuş `BepInEx\interop\` klasörü.

```powershell
# Oyun yolu farklıysa: -p:GameDir="D:\Oyunlar\Check Please"
dotnet build CheckPlease.ModKit -c Release
```

`Directory.Build.props` içindeki `GameDir` oyun klasörünü gösterir. Derleme DLL'i otomatik olarak oyunun `BepInEx\plugins\` klasörüne kopyalar. Oyunun kendi DLL'leri depoda **bulunmaz**; derleme onları kurulu oyunun `BepInEx\interop\` klasöründen okur.

- C# mod şablonu: [`Templates/CodeMod`](Templates/CodeMod)
- Örnek modlar: [`Samples`](Samples) (`TipBoost`, `ModBurger`, `Behavior`, `JsonMod`)
- Yayın paketi: `./package.ps1` (çıktı `dist/` içinde)

## Bilinen sorunlar (IL2CPP)

- **Sınıf ekleme çalışmıyor.** Bu Unity sürümünde Il2CppInterop `Class::Init` fonksiyonunu bulamıyor; `AddComponent<T>()`, kendi `MonoBehaviour`'un veya bir C# delegate'ini `Il2CppSystem.Action`'a çevirmek çöker. ModKit bunların hiçbirini kullanmaz (her şey Harmony ile); modlarında sen de kullanma. Her karede bir şey çalıştırman gerekirse oyunun bir `Update` metoduna Harmony postfix'i ekle.
- **`ImageConversion.LoadImage` çalışmıyor** (`MissingMethodException`). PNG için `SpriteApi.FromPng` kullan; ModKit bunu atlatır.
- **Oyun güncellenince oyun açılışta çökerse** (`BepInEx\ErrorLog.log` içinde `AccessViolationException ... il2cpp_runtime_invoke`): `BepInEx\interop\` eski sürümden kalmıştır. Interop DLL'lerini yeni oyun sürümü için MelonLoader ile yeniden üret ve `BepInEx\interop\` içine kopyala. Log'daki `Interop assemblies are possibly out of date` uyarısı oyun güncellemesinden sonra görünüyorsa bu yüzdendir; yeniden ürettikten sonra uyarıda yazan hash'i `BepInEx\interopssembly-hash.txt` dosyasına yazarak susturabilirsin.
- Log'daki `Failed to preload ... PhysicsCore2DModule` uyarısı zararsızdır.

## Lisans

[MIT](LICENSE). Oyunun kendisi ve içeriği ilgili hak sahiplerine aittir; bu depo oyun dosyası içermez.
