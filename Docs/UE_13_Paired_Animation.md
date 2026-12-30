# UE_13 Paired Animation

Backstab၊ parry ပြီးရင် ထိုးတာ၊ ဖမ်းကိုင်တာလို **လူနှစ်ယောက်ထိနေတဲ့ animation**။ နေရာ၊ မျက်နှာမူရာ၊ အချိန် သုံးခုလုံး ကိုက်ရမယ်။

```csharp
if (backstab.CanPlay(attacker, victim))          // အကွာအဝေးနဲ့ ထောင့် ကိုက်လား
    backstab.Play(attacker, victim).Ended += cutShort => …;
```

- **`PairedAnimation`** asset: role တစ်ခုချင်း (နာမည်၊ montage၊ section၊ ရပ်မယ့်နေရာ)။ တစ်ယောက်က **anchor**၊ မရွေ့ဘူး။ ကျန်သူက သူ့ဆီ `alignTime` အတွင်း လျှောဝင်လာတယ်။
- **လမ်းကြောင်း:** ဇာတ်ကောင်ရဲ့နေရာကို clip ရဲ့ root motion ကနေ **တိုက်ရိုက်တွက်တယ်** (အဆင့်လိုက် ပေါင်းတာမဟုတ်)။ ဒါကြောင့် frame rate ဘယ်လိုဖြစ်ဖြစ် လက်နဲ့ဓား ကိုက်တယ်။
- **အချိန်:** နှစ်ယောက်လုံး နာရီတစ်လုံးတည်း သုံးတယ်။ တစ်ယောက် နှေးရင် (hit stop) နှစ်ယောက်လုံး နှေးတယ်။
- တစ်ယောက် ပြတ်သွားရင် အကုန်ပြတ်တယ်။ Scene အတွင်း နှစ်ယောက်ရဲ့ collider တွေ မတိုက်ဘူး၊ ပြီးရင် ပြန်တိုက်တယ်။
- **အရွယ် (v0.6.0):** တစ်ယောက်ချင်းရဲ့ clip လမ်းက ကိုယ့် scale အတိုင်း။ Role ရဲ့ နေရာကတော့ asset ထဲက မီတာအတိုင်းပဲ၊ မကြီးဘူး။ **Contact** ပါရင် နေရာကို အရွယ်နဲ့ လက်နက်ကနေ တွက်တယ် (v0.38.0၊ [UE_37](UE_37_Paired_Contacts.md))။
- **Inspector:** နှစ်ယောက်လုံးကို timeline ပေါ်မှာ ဖွင့်ကြည့်၊ စက်ဝိုင်းကို ဆွဲပြီး နေရာချိန်လို့ရတယ်။

Unreal ရဲ့ [Contextual Animation](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/ContextualAnimation/FContextualAnimSet) မှာလည်း role နဲ့ warp နေရာ သုံးတယ်၊ ဒါပေမဲ့ [experimental အဆင့်](https://forums.unrealengine.com/t/contextual-animations-and-first-person/2711467)ပဲ ရှိသေးတယ်လို့ forum မှာ ဆိုထားတယ်။

**Game မှာ:** မသုံးသေးပါ။ `P5_11` (critical attack) နဲ့ `ST_04` (stealth attack) အတွက်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| P1 | ဝေးရင်၊ ထောင့်မကိုက်ရင် မစ | အောင် |
| P2 | Anchor လှည့်ရင် နေရာတွေ လိုက်လှည့် | အောင် |
| P3 | 50 fps နဲ့ 8 fps မှာ clip ပြောတဲ့နေရာမှာ 1 mm အတွင်း ဆုံး၊ အမြင့်ပါ / မပါ | အောင် |
| P4 | တစ်ယောက် နှေးရင် နှစ်ယောက်လုံး တစ်ချိန်တည်း | အောင် |
| P5 | တစ်ယောက် ပြတ်ရင် အကုန်ပြတ်၊ `Ended` တစ်ခါပဲ | အောင် |
| P6 | Collider မတိုက်တာ scene အတွင်းပဲ (`holdAtEnd` ပါ) | အောင် |
| P7 | အချိန် ရပ်နေတုန်း (hit stop) Animator က frame တိုင်း မေး (v0.2.2) | နေရာ 0 mm ရွေ့ (အရင်က နောက်ဆုံး frame ရဲ့ လမ်းကို ထပ်ပေါင်းလို့ ပြန်လှုပ်ချိန် ခုန်) |
| P8 | အရွယ် မတူတဲ့ ၂ ယောက်: တစ်ယောက်ချင်း ကိုယ့်အရွယ်အတိုင်း ရောက် (v0.6.0) | အောင် |
