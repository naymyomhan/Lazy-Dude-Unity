# UE_18 လိုင်စင်စစ်ချက်နဲ့ ပထမ version

## ၁။ Unreal source ပါနေလား

Script နဲ့ စစ်တယ်: package ရဲ့ code နဲ့ comment ကို Unreal 5.7 ရဲ့ file ၈,၆၁၈ ခုနဲ့ ယှဉ်တယ် (Abilities, Tags, StateTree, SmartObjects, AIModule, Motion / Animation Warping, Chooser, Contextual Animation, Rewind Debugger, Engine …)။

- Comment စကားလုံး ၇ လုံးဆက်တိုက် တူတာ: **၀**
- Code ၉ လုံးဆက်တိုက် တူတာ: **၇ ခု**၊ အားလုံးက `for (int i = 0; i < count; i++)` လို သာမန်စာကြောင်း။

နာမည်တွေ (Gameplay Ability, State Tree) က သဘောတရားနာမည်တွေပါ၊ code မဟုတ်ဘူး။

## ၂။ နာမည်

"LazyDude"။ Web မှာ နာမည်တူ software ရှာမတွေ့။ အများသုံးဖို့ တကယ်ဖြန့်မယ့်အခါမှ ထပ်စစ်မယ်။

## ၃။ လိုင်စင်

Apache 2.0။ ကိုယ်တိုင်သုံးဖို့နဲ့ သူငယ်ချင်းတွေကို မျှပေးဖို့ (user ဆုံးဖြတ်၊ 2026-12-25)။

## ၄။ Demo game

မပါဘူး။ Arena ဆိုတဲ့ demo တစ်ခု ဆောက်ပြီး module တွေ တွဲအလုပ်လုပ်တာကို စမ်းခဲ့တယ်။ User က package သီးသန့်ပဲ လိုချင်လို့ 2026-12-25 မှာ ဖျက်လိုက်တယ်။

## ၅။ စမ်းသပ်ရလဒ်

| စမ်းတာ | ရလဒ် |
|---|---|
| Project အလွတ်မှာ package ထည့် | ✔ compile error 0၊ package test ၂၃၅ ခု အောင် |
| Build (player) | ✔ Development နဲ့ Release နှစ်မျိုးလုံး run ပြီးပြီ |
| Domain reload ပိတ်ပြီး Play ၃ ခါဆက် | ✔ ဘာမှမကျန်ခဲ့။ (အရင်က `HideFlags.DontSave` ကြောင့် WorldClock၊ Cheat Menu၊ Debugger ကျန်ခဲ့လို့ ပြင်ပြီး package test တစ်ခု ထည့်ထား) |
