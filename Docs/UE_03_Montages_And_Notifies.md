# UE_03 Montages & Notifies

Animation တစ်ခုကို အပိုင်း (section) တွေခွဲ၊ အချိန်မှာ event တွေတင်ပြီး code က နာမည်နဲ့ ဖွင့်တယ်။

| Class | ဘာအတွက် |
|---|---|
| `MontageAsset` | Section များ၊ blend၊ ကိုယ်ဘယ်အပိုင်းကို သုံးမလဲ (mask) |
| `MontagePlayer` | `Play`၊ `Stop`၊ `JumpToSection`။ Character တစ်ယောက်မှာ တစ်ခု |
| `MontagePlayback` | ဖွင့်ထားတဲ့ တစ်ကြိမ်။ `BlendingOut` နဲ့ `Ended` event၊ `SetNextSection` |
| `AnimNotify` / `AnimNotifyState` | အခိုက်အတန့် event / အဖွင့်အပိတ်ရှိတဲ့ window။ Game က ကိုယ့် class ဆက်ခံရေးတယ် |
| ပါပြီးသား | Event (tag ပို့)၊ Tag Window၊ Sound၊ Effect၊ Motion Warping |
| `ISweepNotify` | လမ်းကြောင်းတစ်ခု ဖြတ်သွားတဲ့ window (ဓား၊ လက်သီး၊ ခြေထောက်)။ `Edge` က အစွန်း ၂ ဖက် (object နာမည် ဒါမှမဟုတ် `HumanBodyBones` နာမည်)၊ `RadiusWith` က အထု။ Montage Editor က window တစ်ခုစီရဲ့ လမ်းကြောင်းနဲ့ အထုကို ပြတယ် |
| Section ရဲ့ `start` / `end` | Clip ရဲ့ ဘယ်အပိုင်းကို ဖွင့်မလဲ။ Event အချိန်၊ `MontagePlayback.Time` အားလုံး clip ရဲ့ စက္ကန့် |
| Section ရဲ့ `ownBlend` / `blendIn` | ဒီ section ထဲ ဝင်ချိန် ပုံပြောင်းတာကို montage ရဲ့ blend အစား ကိုယ်ပိုင်အချိန်နဲ့ |
| `AnimatorGraph` | Animator Controller ကို playable graph ထဲ run။ Montage အတွက် controller မှာ state ဆောက်စရာ မလို |

**သိထားရမယ့်အချက်:** Play လုပ်နေတုန်း Animator မှာ controller မရှိတော့ဘူး။ State ဖွင့်တာ၊ parameter ပေးတာကို `AnimatorGraph.Controller` ကနေ လုပ်ရမယ်။ တခြားနည်း (Animator ရဲ့ ကိုယ်ပိုင် graph အပေါ်ထပ်တာ) မှာ avatar mask အလုပ်မလုပ်တာကို စမ်းပြီး တွေ့ထားတယ်။

**Window:** Tools > LazyDude > Montage Editor (montage ကို double-click လည်း ရ)၊ Tools > LazyDude > Animation Import။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| M1 | FPS ဘယ်လောက်နိမ့်နိမ့် event တစ်ခုကို တစ်ခါပဲ ပို့၊ section ရဲ့ နောက်ဆုံးအခိုက်အတန့်မှာရှိတာပါ မလွတ် | အောင် |
| M2 | Window က frame ထဲ ဘယ်နေရာမှာ ပွင့်/ပိတ်လဲ ပြော | အောင် |
| M3 | ကြားဖြတ်ခံရရင် window ပိတ်၊ ကျန်တဲ့ event တိတ်၊ `Ended(true)` | အောင် |
| M4 | ကိုယ့်ဘာသာပြီးရင် blend အချိန်မှန်၊ `Ended(false)` | အောင် |
| M5 | `holdAtEnd` က နောက်ဆုံး pose ကို ထိန်း | အောင် |
| M6 | နောက် section ကို ကျန်တဲ့အချိန် မဆုံးဘဲ ဆက်၊ loop၊ jump | အောင် |
| M7 | Tag Window က tag ပေး၊ ပိတ်ရင်/ပြတ်ရင် ပြန်ယူ | အောင် |
| M8 | Mask ပါတဲ့ montage က လှုပ်ရှားမှုကို မထိ | အောင် |
| M9 | Event တစ်ခုက montage အသစ် ဖွင့်လည်း မပျက် | အောင် |
| M10 | Editor: ဆွဲရွှေ့၊ အရှည်ပြင်၊ copy / paste၊ ဖျက်၊ ခလုတ်များ၊ montage ပြောင်းဖွင့် (mouse event အစစ်နဲ့) | အောင် |
| M11 | Game: playtest ၁၃ မျိုး | ခုတ်၊ ရှောင်၊ ဓားထိ ရလဒ် အရင်အတိုင်း |
| M12 | Section က clip အလယ်ကနေ စ: အဲဒီအပိုင်းက event ပဲ ပို့၊ ဖွင့်တဲ့အချိန် မှန်၊ fps မတူလည်း တူ | အောင် |
| M13 | နောက် section က အလယ်ကနေ စရင် ကျန်တဲ့အချိန် မဆုံး၊ jump လည်း မှန် | အောင် |
| M14 | Section ရဲ့ ကိုယ်ပိုင် blend | အောင် |
| M15 | Clip အပြင် ထွက်နေတဲ့ section၊ section မစခင်က event ကို ပြောပြ | အောင် |
| M16 | Game: clip ၂ ခု ဆက်ထားတဲ့ ခုတ်ချက် 30 / 60 / 120 fps | ဆက်ချိန်နဲ့ ထိချိန် တူ၊ ပုံ ခုန်တာမရှိ |
| M17 | Window ၂ ခုမှာ `Edge` မတူ (ဓားနဲ့ လက်သီး)၊ အထု ပါ | Montage Editor မှာ ကိုယ့်လမ်းကြောင်း၊ ကိုယ့်အထုနဲ့ ပေါ် |
| M18 | `CapsuleLines` ရဲ့ မျဉ်းတိုင်း capsule မျက်နှာပြင်ပေါ်မှာ၊ အလျား 0 ဆို စက်လုံး | အောင် |

M1 က M9 နဲ့ M12 က M15 ကို `Tests/Editor/MontageTests.cs` မှာ၊ M10 ကို package ကို သုံးတဲ့ game ထဲမှာ စမ်းတယ်။
