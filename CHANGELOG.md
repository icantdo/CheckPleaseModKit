# Değişiklik günlüğü

## 0.2.1

- 5 Aralık 2026 oyun güncellemesiyle uyumluluk doğrulandı. Güncelleme yalnızca yeni alan/metot ekliyor; ModKit API'si değişmedi.
- Oyun güncellendikten sonra eski `BepInEx\interop\` DLL'leri açılışta `AccessViolationException` ile çökmeye yol açar. README'deki "Bilinen sorunlar" bölümüne interop'u yeniden üretme adımları eklendi.

## 0.2.0

Check Please! **tam sürümüne** (Unity 6000.5, IL2CPP) geçiş. Demo için 0.1.0 kullanılmaya devam edilebilir.

- **BepInEx 6 (IL2CPP)**: eklenti `BasePlugin` oldu, hedef .NET 6. Oyunun tipleri artık `Il2CppCheckPlease` ad alanında.
- Il2CppInterop bu Unity sürümünde sınıf ekleyemediği için ModKit hiç sınıf eklemiyor: hazır olma kontrolü `GameManager.Update` postfix'i ile, `ModEvents` oyunun `GameEvents` tetikleme metotlarına postfix'lerle çalışıyor.
- IL2CPP bazı `GameEvents` tetikleme metotlarını çağıranların içine gömmüş; bu olaylar başka kaynaktan geliyor: `DayPhaseChanged`/`DayStarted`/`DayEnded` her karede `DayCycleManager.Phase` izlenerek, `CustomerSeated`/`OrderTaken`/`FoodDelivered`/`CustomerLeft` ise `CustomerController.SitDown/ResolveOrder/ReceiveFood/Die/Leave` patch'leriyle.
- Yeni olaylar: `MissionReady`, `BiomeEventWarning/Started/Averted/Cancelled`, `ProficiencyTierUnlocked`, `ShopModeChanged`.
- `ContentApi.AddFood` ve mod.json: `serveTemp` (Hot/Cold/None). Yeni malzeme `Nuts`.
- `Il2CppList.Items(...)`: oyunun IL2CPP listelerini LINQ ile kullanmak için.
- `SpriteApi.FromPng`, bu oyunda bozuk olan `ImageConversion.LoadImage` sarmalayıcısını atlıyor.
- mod.json artık System.Text.Json ile okunuyor; `//` yorumları ve sondaki virgüller kabul ediliyor. Resim yüklenemezse girdi yine yükleniyor (uyarı ile).
- Kendi kendini test logu: her kanca/olayın ilk tetiklenişi `[SelfTest]` ile yazılır (`SelfTestLog` ayarı).
- Açılış log'u harita kimliklerini (`Maps: ...`) listeliyor.
- Tam sürümde kalkan denge değerleri: `premiumChance`, `premiumPayoutMult`, `premiumPreferenceMult`, `tipTierBagMin`, `tipTierStackMin`. 28 yeni değer eklendi (liste açılış log'unda).
- **Modlar için kırılan değişiklikler:** `using CheckPlease;` → `using Il2CppCheckPlease;`, `BaseUnityPlugin`/`Awake`/`Logger` → `BasePlugin`/`Load`/`Log`, hedef `net472` → `net6.0`.

## 0.1.0

İlk sürüm (Check Please! Demo için).

- Altyapı: BepInEx 5 eklentisi, `Game.Ready` olayı, her Harmony yamasının ayrı ayrı uygulanması (oyun güncellenirse tek özellik kaybolur, diğerleri çalışır).
- API: `ModEvents`, `BalanceApi`, `StatApi`, `ContentApi` / `UpgradeEffects`, `SpriteApi`, `ModHooks`.
- Kodsuz mod desteği: `mod.json` (balance, stats, foods, upgrades).
- Şablon (`Templates/CodeMod`) ve örnek modlar (`Samples`).
