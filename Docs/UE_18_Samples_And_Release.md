# UE_18 လိုင်စင်စစ်ချက်၊ Sample နဲ့ ပထမ version

## ၁။ Unreal source ပါနေလား

Script နဲ့ စစ်တယ်: package ရဲ့ code နဲ့ comment ကို Unreal 5.7 ရဲ့ file ၈,၆၁၈ ခုနဲ့ ယှဉ်တယ် (Abilities, Tags, StateTree, SmartObjects, AIModule, Motion / Animation Warping, Chooser, Contextual Animation, Rewind Debugger, Engine …)။

- Comment စကားလုံး ၇ လုံးဆက်တိုက် တူတာ: **၀**
- Code ၉ လုံးဆက်တိုက် တူတာ: **၇ ခု**၊ အားလုံးက `for (int i = 0; i < count; i++)` လို သာမန်စာကြောင်း။

နာမည်တွေ (Gameplay Ability, State Tree) က သဘောတရားနာမည်တွေပါ၊ code မဟုတ်ဘူး။

## ၂။ နာမည်

"LazyDude"။ Web မှာ နာမည်တူ software ရှာမတွေ့။ အများသုံးဖို့ တကယ်ဖြန့်မယ့်အခါမှ ထပ်စစ်မယ်။

## ၃။ လိုင်စင်

Apache 2.0။ ကိုယ်တိုင်သုံးဖို့နဲ့ သူငယ်ချင်းတွေကို မျှပေးဖို့ (user ဆုံးဖြတ်၊ 2026-12-25)။

## ၄။ Sample: Arena

Package Manager ရဲ့ **Samples** tab ကနေ ထည့်လို့ရတဲ့ ကစားကွင်းလေးတစ်ခု။ ဇာတ်ကောင်၊ animation၊ အသံ အကုန် script နဲ့ ကိုယ်တိုင်ထုတ်ထားတာမို့ လိုင်စင်မလိုဘူး။ File နေရာက [`Samples~`](https://docs.unity3d.com/6000.3/Documentation/Manual/cus-samples.html)၊ project ထဲ အလိုလို မပါဘူး။

| Module | Arena ထဲမှာ |
|---|---|
| Tags, Abilities | ခုတ် (combo ၃ ချက်)၊ ရှောင်၊ ဆေးသောက်၊ stamina |
| Montage, Motion Warping | ခုတ်ရင် ရန်သူဆီ ကိုက်အောင်ကပ် |
| Paired Animation | နောက်ကျောက ထိုး |
| Hit Reaction, Ragdoll, Look At | ထိရင် ယိုင်၊ တတိယချက်မှာ လဲပြီး ပြန်ထ၊ ခေါင်းလှည့်ကြည့် |
| Chooser | မှောက် / ပက် အလိုက် ထတဲ့ clip ရွေး |
| State Tree, Perception, Query, Smart Object | ရန်သူ: ခုံမှာထိုင်၊ မြင်ရင်လိုက်၊ ဘေးပတ်၊ ခုတ် |
| Cue, Message | အသံနဲ့ မီးပွား၊ HUD |
| Save | မီးပုံမှာ နားရင် သိမ်း၊ ကွဲသွားတဲ့အိုး ပြန်မပေါ် |
| Debugger, Cheat, Rewind | F1, F4, Tools > LazyDude > Rewind |

## ၅။ စမ်းသပ်ဇယား

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| A1 | Project အလွတ်မှာ package ထည့်၊ sample ထည့်၊ compile error 0 | ✔ error 0။ Package test ၂၃၅ ခုလည်း အဲ့ဒီမှာ အောင် |
| A2 | Data Validation: ပြဿနာ 0 | ✔ asset ၆၉ ခု၊ ပြဿနာ 0 |
| A3 | ခုတ် combo ၃ ချက် ထိ၊ ရန်သူ လဲပြီး ပြန်ထ | ✔ HP 100 → 82 → 64 → 35၊ လဲ၊ ၂.၉ စက္ကန့်မှာ ပြန်ထ |
| A4 | ရန်သူက မြင်၊ လိုက်၊ ခုတ်၊ ရှောင်ရင် မထိ | ✔ ရပ်နေရင် ၅ ချက်မှာ ၅ ချက်ထိ၊ ရှောင်ရင် ၇ ချက်မှာ 0 |
| A5 | နောက်ကျောထိုး: ဓားနဲ့ ကျောကိုက်၊ သေရင် လဲ | ✔ အကွာအဝေး 1.00 m၊ ထောင့် 0.0°၊ ragdoll |
| A6 | ဆေးသောက် HP တက်၊ stamina ကုန်ရင် မခုတ်နိုင် | ✔ |
| A7 | နားပြီးရင် သိမ်း၊ ပြန်ဖွင့်ရင် အတူတူ | ✔ နေရာ၊ HP၊ ကျန်တဲ့အိုး ၈ လုံး အတူတူ |
| A8 | Build (player) ထုတ်ပြီး error မရှိ | ✔ Development နဲ့ Release နှစ်မျိုးလုံး run ပြီးပြီ |
| A9 | ပုံ၊ HUD ကြည့်လို့ကောင်း | ✔ |
| A10 | Domain reload ပိတ်ပြီး Play ၃ ခါဆက် | ✔ ဘာမှမကျန်ခဲ့။ (အရင်က `HideFlags.DontSave` ကြောင့် WorldClock၊ Cheat Menu၊ Debugger ကျန်ခဲ့လို့ ပြင်ပြီး package test တစ်ခု ထည့်ထား) |
| A11 | F1၊ F4၊ Rewind ကို Arena မှာ | ✔ ragdoll ဖြစ်နေတဲ့ ရန်သူကိုပါ နောက်ပြန်ပြ |

## ၆။ Sample ကို ပြင်ချင်ရင်

LazyDude project ရဲ့ `Assets/Arena` မှာ ပြင်ပြီး menu က **LazyDude Project** ထဲက **Save Arena Into the Package** ကို နှိပ်။ အဲ့ဒါက package ရဲ့ `Samples~/Arena` ထဲ ကူးထည့်ပေးတယ်။ စမ်းဖို့ `bash Tools/arena/tests.sh Fight Guard Stab Rest Load`။ ပုံစံ၊ clip၊ data၊ scene ကို ထုတ်တဲ့ script တွေက `Tools/arena/make.sh` မှာ။
