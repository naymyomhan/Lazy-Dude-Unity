# UE_01: Package အခြေခံ

2026-12-25 · အခြေအနေ: **အတည်ပြုရန်** · Code မရေးရသေးပါ

**ပန်းတိုင်:** `LazyDude` package တစ်ခု ရှိပြီး၊ ဒီ game က အဲ့ဒါကို တကယ်သုံးနေ၊ test run လို့ရ၊ project အသစ်တစ်ခုထဲ ထည့်လည်း အလုပ်လုပ်ရမယ်။ Game ရဲ့ လှုပ်ရှားမှု လုံးဝ မပြောင်းရ။

## ၁။ ဘာဆောက်မလဲ

```
Packages/com.lazydude.framework/
  package.json          နာမည်၊ version 0.1.0၊ Unity 6000.7
  README.md             ဘာလဲ၊ ဘယ်လိုထည့်မလဲ
  CHANGELOG.md
  LICENSE.md            "မဖြန့်သေးပါ"။ လိုင်စင်အစစ်ကို UE_18 မှာ ရွေးမယ်
  Runtime/Core/         LazyDude.Core.asmdef
    LazyMath.cs
    PoseMath.cs
  Tests/Editor/Core/    LazyDude.Core.Tests.asmdef
    LazyMathTests.cs  PoseMathTests.cs  PackageRulesTests.cs
```

- **Module တစ်ခု = assembly တစ်ခု။** `Tags`၊ `Animation`၊ `Abilities` စတာတွေကို သူ့ task ရောက်မှ ဆောက်မယ်။ Folder အလွတ် ကြိုမဆောက်ဘူး။
- **Namespace:** Core က `LazyDude`၊ တခြား module က `LazyDude.Tags` ပုံစံ။
- Core ထဲ ဝင်မယ့်ဟာက module နှစ်ခုနဲ့အထက် သုံးတဲ့ အသေးစား helper ပဲ။

## ၂။ Game ထဲက ဘာရွှေ့မလဲ

| အခု | ဖြစ်သွားမှာ | ဘာလို့ |
|---|---|---|
| `Scripts/Core/UnrealMath.cs` | Package ထဲ `LazyMath` | Animation module တွေ အကုန် သုံးရမယ်။ နာမည်မှာ Unreal မပါအောင် |
| `UnrealMath.Gravity` | `CharacterMotor` ထဲ | သူတစ်ခုတည်း သုံးတယ်၊ game ရဲ့ တန်ဖိုး |
| `Scripts/Core/PoseMath.cs` | Package ထဲ `PoseMath` | အပေါ်ကအတိုင်း |
| `GameLayers.cs`၊ `SoundBank.cs` | မရွှေ့ | Game ရဲ့ layer နံပါတ်။ SoundBank ကို UE_26 မှာ cue နဲ့ အစားထိုးပြီး ဖယ်လိုက်ပြီ။ |

တွက်နည်း မပြောင်းဘူး၊ နာမည်နဲ့ နေရာပဲ ပြောင်းမယ်။ သုံးထားတဲ့ game ဖိုင်တွေကို လိုက်ပြင်ပြီး အဟောင်း ၂ ဖိုင်ကို ဖျက်မယ်။

## ၃။ စည်းမျဉ်း

1. Package က game ကို မသိရ။ Unity က asmdef ကနေ `Assembly-CSharp` ကို သုံးခွင့်မပေးလို့ class ကို မှားသုံးရင် compile မအောင်ဘူး။ `DNGU` နာမည်နဲ့ `Assets/_Project` လမ်းကြောင်းကို test နဲ့ စစ်မယ်။
2. Public class နဲ့ method တိုင်းမှာ ရှင်းလင်းချက် comment ပါရမယ်။
3. Game က package ကို `using LazyDude;` နဲ့ သုံးတယ်။ Game ဘက်မှာ asmdef မလိုသေးဘူး။

## ၄။ စမ်းသပ်ဇယား

| # | စမ်းမှာ | ဖြစ်ရမယ့်ရလဒ် |
|---|---|---|
| F1 | Compile | Error 0 |
| F2 | Package Manager window မှာ ကြည့် | LazyDude 0.1.0 ပေါ်တယ် |
| F3 | `LazyMath` test: InterpTo က ပစ်မှတ်ကို မကျော်၊ speed 0 ဆို ချက်ချင်းရောက်၊ 350° ကနေ 10° ကို အနီးဘက်က လှည့် | အောင် |
| F4 | `PoseMath` test: `RelativeTo` လုပ်ပြီး ပြန်ပေါင်းရင် မူလ pose ရ | အောင် |
| F5 | Package ထဲ `DNGU` / `Assets/_Project` ပါမပါ | မပါ |
| F6 | စာသားမှားတစ်ခု တမင်ထည့်ပြီး F5 ကို ပြန် run | Test ကျ (စစ်တာ တကယ်အလုပ်လုပ်ကြောင်း) |
| F7 | Project အလွတ်တစ်ခုထဲ package ထည့်ပြီး ဖွင့် | Error 0၊ test အကုန်အောင် |
| F8 | Playtest ၁၃ မျိုး | အရင်ရလဒ်နဲ့ တူ၊ error 0 |
| F9 | `UnrealMath` ကို project ထဲ ရှာ | မကျန်တော့ |

F7 အတွက် project အလွတ်ကို ယာယီ folder ထဲ ဆောက်ပြီး ပြီးရင် ဖျက်မယ်။ F8 က အသံပိတ်ပြီး Play Mode ဖွင့်မယ်။

## ၅။ သုံးထားတဲ့ အချက်အလက်

- Unity ရဲ့ [package layout](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/cus-pkg-lp/cus-pkg-development/cus-pkg-structure/cus-layout.md): `Runtime`၊ `Editor`၊ `Tests` ခွဲပြီး တစ်ခုစီမှာ asmdef။
- Unity ရဲ့ [package test](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/cus-pkg-lp/cus-pkg-development/cus-tests.md): `Packages/` ထဲက package ရဲ့ test တွေက သီးသန့် ဖွင့်ပေးစရာ မလို။
