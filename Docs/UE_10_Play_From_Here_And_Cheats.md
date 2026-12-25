# UE_10 Play From Here & Cheats

**Play From Here:** Scene view ရဲ့ အပေါ်တန်းက ခလုတ်၊ ဒါမှမဟုတ် **Alt+Shift+P**။ ကိုယ်ကြည့်နေတဲ့ မြေပြင်ကနေ စကစားတယ်။ နံရံကို ကြည့်နေရင် နံရံရှေ့မှာ ချပေးတယ်။

- Player ကို Unity ရဲ့ `Player` tag နဲ့ ရှာတယ်။
- Camera ပါ လိုက်စေချင်ရင် `ITeleportable` ကို implement လုပ် (`PlayerCharacter` မှာ လုပ်ပြီး)။

**Cheats:** game ထဲ **F4**၊ ဒါမှမဟုတ် **Tools > LazyDude > Cheats** window။

```csharp
[Cheat("No Death", Category = "Player")] public static bool NoDeath { get; set; }   // အဖွင့်အပိတ်
[Cheat("Set Health", Key = "F6")] static void SetHealth(float value = 50f) { ... }  // တန်ဖိုးတောင်း၊ ခလုတ်
```

- F4 ဖွင့်ထားတုန်း game ရပ်နေတယ်၊ စာရိုက်လို့ character မရွေ့။ ဖွင့်ထားတဲ့ cheat ကို ညာဘက်အပေါ်မှာ အမြဲပြ။
- ပါပြီးသား: World Speed၊ No Cost၊ No Cooldown။ Game ထဲ: No Death၊ Full Health၊ Kill Target၊ Kill All၊ Spawn (`CheatSpawner`)။
- Release build မှာ menu မပါဘူး။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| K1–K2 | တန်ဖိုးများ၊ မှားရိုက်ရင် ရှင်းပြ၊ အဖွင့်အပိတ်၊ ရှာ | အောင် |
| K3 | Play Mode: F4၊ မြှား၊ Enter၊ Esc၊ keyboard အစစ် | အောင် |
| K4 | No Death ဖွင့်ပြီး damage 80 × 3 | HP 1 ကျန် |
| P1 | Play From Here: လိုချင်တဲ့နေရာနဲ့ ရောက်တဲ့နေရာ | 7 cm ကွာ၊ မြင်ကွင်းဘက် တူ |
