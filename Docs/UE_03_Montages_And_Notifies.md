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

**Montage Editor က attack တစ်ခုလုံးကို ပြတယ် (v0.49.0):** Section တစ်ခုကို ရွေးရင် သူနဲ့ အလိုလို ဆက်တဲ့ section အားလုံး (`Then`) ကို timeline တစ်ခုတည်းမှာ ဆက်ပြပြီး character လည်း အစကနေ အဆုံးထိ play တယ်။ Ruler က player မြင်ရတဲ့ စက္ကန့် (section ရဲ့ Speed ပါပြီးသား)၊ event ရဲ့ `Time` နဲ့ `Duration` field လည်း အဲ့ဒီအတိုင်း။ `From` / `To` ကတော့ clip ရဲ့ စက္ကန့်။ Event တစ်ခုက သူ့ section အပြင်ကို မထွက်ဘူး၊ ဆွဲရင် အဲ့ဒါကို ပြောပြတယ်။

**တခြား skeleton ရဲ့ clip (Mixamo စသဖြင့်) (v0.10.0):** Animation Import ရဲ့ **Settings** ထဲက **Other Skeletons** မှာ အဲ့ skeleton နဲ့ character တစ်ခု (T-pose၊ Humanoid) ထည့်ထားရင် သူ့ clip တွေကို တိုက်ရိုက် သွင်းလို့ရတယ်။ Clip မှာ mesh မလို၊ root bone မလို။ Root bone မရှိတော့ character ဘယ်ရောက်လဲကို ကိုယ်ကနေ တွက်တယ် (`BodyPath`): ခြေ ၂ ဖက်လုံး မြေမှာရှိရင် ခြေ ၂ ဖက်ကြား၊ မဟုတ်ရင် တင်ပါးနောက် လိုက်။ အမြင့်က ခြေအောက်က မြေ။ Loop ဖြစ်တဲ့ လမ်းလျှောက် clip (**Cycle**) နဲ့ နေရာမှာ လှည့်တဲ့ clip (**Turn**) လည်း ရတယ် (v0.51.0): Cycle က တင်ပါးရဲ့ ပထမနေရာကနေ နောက်ဆုံးနေရာထိ မှန်မှန် သွား၊ Turn က တင်ပါး လှည့်သလောက် လှည့် (`RawClip.FindWay`)၊ ကြားက ယိမ်းတာက pose ထဲမှာ ကျန်။ Root bone မပါရင် Stop ပဲ မရဘူး။ T-pose ကို သီးသန့်ယူရတာက: Unity က mesh မပါတဲ့ clip ရဲ့ ပထမ frame ကို T-pose လို့ ယူပြီး ကြွက်သားတန်ဖိုး လွဲလို့ (စမ်းပြီး တွေ့တာ)။

**အရိုးနာမည်တူပြီး အရွယ်မတူတဲ့ character တွေ (v0.17.0):** Clip တစ်ခုချင်းကို သူ့ကို လုပ်ခဲ့တဲ့ character ရဲ့ avatar နဲ့ ဖတ်ရတယ်။ Unity က ကိုယ်အမြင့်ကို အဲ့ avatar ရဲ့ `humanScale` နဲ့ စားလို့ ပိုပုတဲ့သူရဲ့ avatar နဲ့ ဖတ်ရင် လေပေါ်မျောပြီး ပိုမြင့်တဲ့သူနဲ့ ဖတ်ရင် မြေထဲနစ်တယ်။ ဒါကြောင့် နာမည်တူတဲ့ **Other Skeletons** ထဲက လက်နဲ့ ခြေ အရိုးအရှည် အနီးဆုံးတစ်ခုကို ယူတယ်၊ 2% ထက် ကွာရင် မသွင်းဘဲ ဘယ် character ထည့်ရမလဲ ပြောတယ် (`RawClip.SkeletonOf`)။ ပေါင်နဲ့ ခြေသလုံး အချိုးမတူလို့ ကျန်တဲ့ စင်တီမီတာအနည်းငယ်ကို clip ထဲက ခြေနေရာ (Foot IK) နဲ့ ဖြေရှင်းတယ်: montage၊ preview၊ မှတ်ထားတဲ့ အရိုးလမ်းကြောင်း အကုန် `ClipPose.Create` တစ်ခုတည်းကနေ ဖွင့်လို့ တိုင်းတာတာနဲ့ မြင်ရတာ တူတယ်။ ကိုယ်ပိုင် skeleton ရဲ့ clip တွေ မပြောင်းဘူး (တိုင်းပြီး)။ Project ရဲ့ character နဲ့ပါ အရိုးနာမည် တစ်ထပ်တည်းဖြစ်နေတဲ့ skeleton ဆိုရင်လည်း အတူတူပဲ၊ အရိုးအရှည်နဲ့ ဆုံးဖြတ်တယ် (v0.34.0)။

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
| M19 | အနိမ့်ကို ခုန်ချတဲ့ clip: အမြင့်က ကိုယ်နဲ့အတူ ကျ၊ ရှေ့ကိုလည်း လိုက်၊ ဘယ် frame မှာမှ မခုန် | အောင် |
| M20 | ညီတဲ့မြေပေါ် ခုန်တာ၊ ထိုင်ချတာ၊ ကိုယ်ယိမ်းတာ: character နေရာ မပြောင်း | အောင် |
| M21 | လေထဲမှာ စတဲ့ clip | စတဲ့အမြင့်ကနေ မှန်မှန် ကျ |
| M22 | Mixamo clip ၃ ခုကို mesh မပါဘဲ သွင်း၊ mesh ပါတဲ့ မူရင်းနဲ့ ယှဉ် | ကြွက်သားတန်ဖိုး အများဆုံး 0.06 ကွာ (လက်ချောင်း) |
| M23 | `Tick` ပြီးမှ `Stop` ဒါမှမဟုတ် `JumpToSection` (v0.13.1) | အောက်က pose နဲ့ section အစကို အဲ့ဒီ frame မှာပဲ ပြ၊ နောက် frame မှာ မခုန် |
| M24 | Montage လုပ်နေတုန်း `AddLayer(…, lowest: true)` (v0.29.0) | Montage ရဲ့ အောက်၊ controller ရဲ့ အပေါ်မှာ ရောက် |
| M25 | `JumpToSection("B", into)`: section အလယ်ကို ခုန် (v0.35.0) | အဲ့နေရာမှာ ပွင့်နေရမယ့် window တွေ ချက်ချင်း ပွင့်၊ မခုန်ဘဲ ပိတ်မယ့်အချိန်မှာပဲ ပိတ်၊ အရင်က event တွေ မထွက် |
| M26 | Section တစ်ခုက ဘယ် run ထဲကလဲ (`MontageChecks.RunOf`): run ၂ ခုက အဆုံး တူရင် နောက်ဆုံးကြည့်ခဲ့တာ၊ အချင်းချင်း ပြန်ဆက်တာ | အစ section ကနေ ပြ၊ အဆုံးမဲ့ မလည် |
| M27 | Speed မတူတဲ့ section တွေ ဆက်ပြ | Player မြင်ရတဲ့ စက္ကန့်၊ ရွေးတဲ့ section ရဲ့ အစကို playhead ရောက် |
| M28 | Bar ကို ဆွဲ၊ click ပဲ နှိပ်၊ section အပြင် ဆွဲ | Clip ရဲ့ စက္ကန့်နဲ့ မှန်မှန် သိမ်း၊ click က ဘာမှ မပြောင်း၊ section ထဲမှာပဲ ရပ် |
| M29 | Zoom (wheel၊ − / +၊ Fit) | Run တူရင် zoom မပြောင်း၊ run အသစ်ဆို အကုန်ပြ၊ 0.1 s အထိ ချဲ့လို့ရ |
| M30 | Section ပြောင်းရွေးတဲ့ ကြာချိန် (game ရဲ့ prefab ၃၀၊ တကယ့် mouse event နဲ့ 1 s ကြာ ဆွဲ) | 2,700 ms ကနေ 10 ms အောက်၊ ဆွဲနေတုန်း bar လက်ထဲက မလွတ် |
| M31 | Root bone မရှိတဲ့ clip ကို Cycle၊ Turn၊ Action အဖြစ် ဖတ် (v0.51.0) | Cycle မှန်မှန်၊ Turn က တင်ပါးအတိုင်း၊ Action က အရင်အတိုင်း။ Mixamo crouch clip ၆ ခုနဲ့ game ထဲမှာ စစ် |
| M32 | Footfall tag ကို ပြောင်းပြီး ပြန်ရေး (v0.51.0) | ခြေတစ်လှမ်းမှာ event တစ်ခုတည်း၊ parent/child tag အဟောင်း မကျန်၊ တခြား event မပျောက် |

M1 က M9၊ M12 က M15၊ M23 နဲ့ M25 ကို `Tests/Editor/MontageTests.cs` မှာ၊ M19 က M21 ကို `LocomotionTests.cs` မှာ၊ M26 က M29 ကို `MontageRunTests.cs` မှာ၊ M22 နဲ့ M30 ကို ဂိမ်းထဲမှာ၊ M10 ကို package ကို သုံးတဲ့ game ထဲမှာ စမ်းတယ်။
