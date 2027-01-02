# LazyDude package plan

Task ID ရှေ့က `UE_` ဆိုတာ "Unreal ကနေ နမူနာယူတဲ့ system" လို့ ဆိုလိုတယ်။

2026-12-25 · အခြေအနေ: **အကုန်ပြီးပြီ**

**ပန်းတိုင်:** Unreal မှာ သုံးနေကျ gameplay system နဲ့ tool တွေကို Unity project တိုင်းမှာ ပြန်သုံးလို့ရတဲ့ package တစ်ခု။ Game တစ်ခုက ပထမဆုံး သုံးတဲ့ project ဖြစ်ပြီး အလုပ်လုပ်မလုပ် စမ်းတဲ့နေရာလည်း ဖြစ်တယ်။

## ၁။ ဘာတွေပါမလဲ

| ID | Unreal မှာ | Package ထဲမှာ | အခုအခြေအနေ |
|---|---|---|---|
| UE_01 | Plugin / Module | Package အခြေခံ၊ assembly ခွဲတာ၊ test | ပြီးပြီ |
| UE_02 | Gameplay Tags | `State.Attacking` လို အဆင့်ဆင့် tag၊ container၊ Inspector မှာ စာရင်းထဲက ရွေး | ပြီးပြီ |
| UE_03 | Anim Montage, Anim Notify, Notify State | Montage player၊ Montage Editor၊ Animation Import။ Game တိုင်းက notify class ကိုယ်တိုင်ရေးလို့ရမယ် | ပြီးပြီ |
| UE_04 | Motion Warping | Window တစ်ခုစီမှာ ရွှေ့ / လှည့် / အမြင့် ရွေး၊ Montage Editor မှာ ကြည့် | ပြီးပြီ |
| UE_05 | Sync Groups, Distance Matching, Inertialization, Orientation Warping, Gait Pace, Foot IK | Locomotion အတွက် အစိတ်အပိုင်းတွေ | ပြီးပြီ |
| UE_06 | GAS: Attribute Set, Gameplay Effect | Attribute၊ Instant / Duration / Infinite effect၊ modifier၊ stacking၊ execution calculation | ပြီးပြီ |
| UE_07 | GAS: Ability System Component, Gameplay Ability, Ability Task | Ability ပေး / စ / ရပ်၊ cost၊ cooldown၊ tag နဲ့ ပိတ်တာ၊ montage နဲ့ event စောင့်တဲ့ task | ပြီးပြီ |
| UE_08 | GAS: Gameplay Cue | Tag တစ်ခုကနေ အသံ၊ effect ဖွင့် | ပြီးပြီ |
| UE_09 | Gameplay Debugger | Play လုပ်နေတုန်း tag၊ attribute၊ effect၊ ability၊ AI ကို ပုံပေါ်မှာ ပြ | ပြီးပြီ |
| UE_10 | Play From Here, Cheat Manager | ကြည့်နေတဲ့နေရာက စ၊ cheat command | ပြီးပြီ |
| UE_11 | Data Validation | Asset အကုန်စစ်၊ game က စည်းမျဉ်းကိုယ်တိုင် ထည့် | ပြီးပြီ |
| UE_12 | Data Table | Asset အများကြီးကို ဇယားတစ်ခုထဲ ယှဉ်ပြင် | ပြီးပြီ |
| UE_13 | Contextual Animation | နှစ်ယောက်တွဲ animation ကို နေရာကိုက် ချိန် | ပြီးပြီ |
| UE_14 | Environment Query System | AI က နေရာကောင်း ရွေး | ပြီးပြီ |
| UE_15 | Look At | ခေါင်းနဲ့ ကြည့် | ပြီးပြီ |
| UE_16 | Physical Animation | ထိရင် တုန်၊ သေရင် ragdoll | ပြီးပြီ |
| UE_17 | Rewind Debugger | မှတ်ထားတဲ့ play ကို နောက်ပြန်ကြည့် | ပြီးပြီ |
| UE_18 | — | လိုင်စင်စစ်၊ လမ်းညွှန်၊ ပထမ version | ပြီးပြီ |
| UE_19 | StateTree | AI နဲ့ boss phase ကို data အဖြစ် ဆောက် | ပြီးပြီ |
| UE_20 | AI Perception | မြင် / ကြား / ထိ အာရုံ၊ မှတ်ဉာဏ် | ပြီးပြီ |
| UE_21 | Custom Time Dilation | Character တစ်ယောက်ချင်း အချိန်နှေး | ပြီးပြီ |
| UE_22 | SaveGame | Slot အလိုက် သိမ်း၊ version ပြောင်းလည်း ဖွင့်လို့ရ | ပြီးပြီ |
| UE_23 | Gameplay Message (Lyra) | Tag နဲ့ သတင်းပို့ / နားထောင် | ပြီးပြီ |
| UE_24 | Chooser | အခြေအနေအလိုက် animation ရွေးတဲ့ ဇယား | ပြီးပြီ |
| UE_25 | Smart Objects | Level ထဲက သုံးလို့ရတဲ့ နေရာတွေ၊ ကြိုမှာထား | ပြီးပြီ |
| UE_26 | Physical Material (Surface Type) | မျက်နှာပြင်အလိုက် အသံ၊ effect | ပြီးပြီ |
| UE_27 | Two Bone IK / Full Body IK | လက်၊ ခြေကို ထိတဲ့နေရာမှာ တိတိကျကျ ထား၊ လှေကားတက် | ပြီးပြီ |
| UE_28 | — (Unreal မှာ အသင့်မရှိ) | အများနဲ့တစ်ယောက် တိုက်ရင် အလှည့်ကျ ခုတ်၊ နေရာခွဲ ရပ် | ပြီးပြီ |
| UE_29 | — (StateTree ရဲ့ utility / weight ရွေးချယ်မှုနဲ့ နီးစပ်) | တိုက်ခိုက်ပုံကို အကွာအလိုက် ဇယားတစ်ခုအဖြစ် ဆောက်၊ ဆက်ခံ၊ ကြည့်ပြီးပြင် | ပြီးပြီ |
| UE_30 | Hand pose blending (Layered blend per bone) | လက်ချောင်းကို ကိုင်ထားတဲ့အရာအလိုက် ကွေး | ပြီးပြီ |
| UE_31 | — (Data Asset တွေကို Property Matrix နဲ့ ပြင်တာနဲ့ နီးစပ်) | ရန်သူ၊ လက်နက် စတာတွေကို စာရင်းနဲ့ စာမျက်နှာအဖြစ် ပြင် (Data Catalog) | အဆင့် ၁ ကနေ ၄ အထိ အကုန် ပြီးပြီ |
| UE_32 | Projectile Movement Component | ပျံသွားတဲ့အရာ: montage က လွှတ်၊ လိုက်တာ၊ ကျတာ၊ ကျယ်တာ | ပြီးပြီ |
| UE_33 | Interaction (Lyra ရဲ့ interaction ability ပုံစံ) | Level ထဲက အရာကို ခလုတ်တစ်ခုနဲ့ သုံး: တံခါး၊ မောင်းတံ၊ နားတဲ့နေရာ | ပြီးပြီ |
| UE_34 | Asset Manager ရဲ့ Primary Asset Id နဲ့ နီးစပ် | Save ထဲကနေ prefab / asset ကို ID နဲ့ ညွှန်း၊ စာရင်းကို editor က ဖြည့် | ပြီးပြီ |
| UE_35 | Camera Shake၊ Force Feedback | မြင်ကွင်းနဲ့ gamepad တုန်တာကို cue ထဲမှာ data အဖြစ် | ပြီးပြီ |
| UE_36 | Trunk Balance | အပေါ်ပိုင်းပဲ လုပ်ရင်း လမ်းလျှောက်ချိန် ကိုယ်က တင်ပါးနဲ့အတူ မယိမ်းဖို့ | ပြီးပြီ |
| UE_37 | Paired Contacts | Death blow လို scene မှာ ဓားက ဘယ်အရွယ်၊ ဘယ်လက်နက်နဲ့မဆို ကိုယ်ကို တကယ်ဖြတ်ဖို့ | ပြီးပြီ |
| UE_38 | Side Choice | ပတ်လျှောက်၊ ဘေးခုန်ရင် ဘယ်ဘက်လဲ ရွေးဖို့၊ အရင်သွားခဲ့တဲ့ဘက် ဆက်သွားဖို့ | ပြီးပြီ |
| UE_39 | Hovering Projectiles | လေပေါ်မှာ ဝဲပြီးမှ တစ်ခုပြီးတစ်ခု ပျံဝင်တဲ့ လက်နက်တွေ၊ ပျံတာက ဘယ်အချိန်ထိ လိုက်မလဲ | ပြီးပြီ |
| UE_40 | Areas and Weapon Trails | မြေပြင် အချက်တွေ (180°၊ 360°၊ အကွင်း၊ အတန်း၊ ခြေရင်း) နဲ့ မြင်ရတဲ့ပုံ၊ ဓားလမ်းကြောင်း | ပြီးပြီ |
| UE_41 | Powers | Tag နဲ့ ပြီးတဲ့ effect၊ လက်ထဲက လက်နက်တစ်လျှောက် ကပ်တဲ့ particle | ပြီးပြီ |
| UE_42 | Part Labels | အတုံးတွေကို နံပါတ်၊ နာမည်တပ်၊ ဘယ်ကလာ၊ ဘယ်သူသုံးလဲ ပြတဲ့ Parts window၊ ရှာလို့ရတဲ့ ရွေးတဲ့ menu | ပြီးပြီ |
| UE_43 | Combat Moves | အဆင်သင့် move တွေ (တိုက်၊ combo၊ ခုန်ရှောင်၊ ကာ၊ parry၊ အားဖြည့်၊ အခွင့်စောင့်)၊ attack အခြေခံ၊ လက်နက်နဲ့ လက်သီး ထိမှု | ပြီးပြီ |
| UE_44 | Moves You Can See | Moveset window မှာ အပေါ်စီးမြေပုံ၊ move ကို character နဲ့ လှုပ်ပြတဲ့ ရုပ်၊ အချိန်မျဉ်း | ပြီးပြီ |
| UE_45 | Data You Can See | Data Catalog မှာ file ချိတ်ဆက်ပုံ၊ ပုံနဲ့ bar ကတ်၊ attack အချိန်မျဉ်း | ပြီးပြီ |
| UE_46 | Part Pictures | Menu နဲ့ Parts window မှာ move တစ်ခုချင်းရဲ့ လှုပ်ပြတဲ့ ပုံလေး | ပြီးပြီ |
| UE_47 | Awareness | AI က ဖြည်းဖြည်းချင်း သိလာတဲ့ meter၊ ဘယ်လောက်မြင်ရလွယ်လဲ၊ အသံ၊ လိုက်ရှာတာ | ပြီးပြီ |
| UE_48 | Fight Phases | Moveset မှာ phase၊ ဘယ်တော့ပြောင်း၊ ဘယ် move နဲ့ ကြေညာ၊ အဲ့ကစပြီး ဘယ် Moveset | ပြီးပြီ |

**မပါတာ:** GAS ရဲ့ network replication နဲ့ prediction (single-player ဖြစ်လို့)၊ Blueprint graph (ability ကို C# နဲ့ ရေးမယ်၊ effect ကို Inspector မှာ data အဖြစ် ပြင်မယ်)၊ Motion Matching (clip အများကြီး လိုလို့)။

## ၂။ ဘယ်အစဉ်နဲ့ လုပ်မလဲ

| အဆင့် | Package | Game မှာ ချက်ချင်း သုံးမယ့်နေရာ |
|---|---|---|
| ၁ | UE_01, UE_02, UE_03, UE_04 | ရှိပြီးသား တိုက်ကွက်တွေ |
| ၂ | UE_06, UE_07, UE_08, UE_09, UE_21 | `P5_06`, `P5_07`, `P5_09`, `P5_10` |
| ၃ | UE_10, UE_11, UE_12, UE_23, UE_24, UE_26 | နေ့စဉ်အလုပ်၊ data၊ ခြေသံနဲ့ ထိသံ |
| ၄ | UE_19, UE_20, UE_14, UE_25 | `P5_14`, `P5_18`, `P5_21`, `ST_01` |
| ၅ | UE_05, UE_13, UE_15, UE_16, UE_17, UE_22 | `P5_11`, `P5_17`, `ST_01`, `ST_04` |
| ၆ | UE_18 | တခြားသူတွေကို မပေးခင် |

ID က အမြဲတမ်း နံပါတ်ပါ၊ လုပ်မယ့်အစဉ်က ဒီဇယားအတိုင်းပါ။

**ပြီးပြီလို့ သတ်မှတ်ချက် (module တိုင်း):** spec နဲ့ စမ်းသပ်ဇယား အတည်ပြုပြီး၊ edit-mode test အောင်၊ အဲ့ဒီ game က ဒါကို တကယ်သုံးပြီး playtest ရလဒ် မပျက်၊ အဟောင်း code ဖယ်ပြီး။

## ၃။ Package ပုံစံ

```
Packages/<package id>/
  package.json  README.md  CHANGELOG.md  LICENSE.md
  Runtime/   Tags  Animation  Abilities  AI  Debugging
  Editor/    Tags  Animation  Abilities  Validation
  Tests/     Editor  Runtime
```

- Folder တစ်ခုစီက assembly (`.asmdef`) တစ်ခု။ Abilities က Tags နဲ့ Animation ကို သုံးတယ်၊ ပြောင်းပြန် မသုံးရ။ Montage ပဲ လိုတဲ့ project က GAS code ကို မထိဘဲ သုံးလို့ရမယ်။
- **Package က game ကို မသိရ။** `CharacterMotor`၊ `CombatComponent`၊ prefab path တွေ package ထဲ မပါရ။ လိုရင် interface ဒါမှမဟုတ် setting နဲ့ ယူမယ်။
- **Montage event:** အခု `MontageEvent` enum က ဒီ game အတွက် ပုံသေ။ Unreal လို `AnimNotify` နဲ့ `AnimNotifyState` class ဖြစ်မယ်၊ game တိုင်းက ကိုယ့် class ထည့်လို့ရမယ်။ Montage ၇ ခုကို ပုံစံသစ်ကို ပြောင်းပေးမယ်။
- Package မှာ project နဲ့ git repo သက်သက် ရှိတယ်: [Lazy-Dude-Unity](https://github.com/naymyomhan/Lazy-Dude-Unity)။ Game တွေက အဲ့ဒီကနေ version tag နဲ့ ယူသုံးတယ်၊ ဒီမှာပြင်ရင် version အသစ်ထုတ်ပြီး game က အဲ့ဒါကို ရွေးမှ ရောက်တယ်။ ထုတ်နည်းက `README.md` မှာ။
- ဖိုင်ရွှေ့ရင် `.meta` ပါ ရွှေ့မယ်။ GUID မပြောင်းလို့ prefab တွေ မပျက်ဘူး။

## ၄။ GAS က Unreal က GAS ပဲလား

ဟုတ်တယ်၊ အပိုင်း ၆ ခုလုံး ပါမယ်: **Ability System Component၊ Attribute Set၊ Gameplay Effect၊ Gameplay Ability၊ Gameplay Tag၊ Gameplay Cue**။ နာမည်နဲ့ အလုပ်လုပ်ပုံကို Unreal အတိုင်း ထားမယ်၊ ဒါမှ Unreal စာတွေ၊ video တွေကို ဖတ်ပြီး သုံးလို့ရမယ်။

ဒါက အရင် plan ကို ပြောင်းတာပါ။ အရင်က `P5_07` မှာ "effect system မလုပ်၊ function တစ်ခုပဲ"၊ `P5_09` မှာ "ability class လေးတွေ" လို့ ရေးထားတယ်။ Project တစ်ခုတည်းအတွက်ဆို အဲ့ဒါက လုံလောက်တယ်။ Project တိုင်းအတွက်ဆို GAS အပြည့်က သင့်တော်တယ်။

Unity အတွက် ရှိပြီးသား GAS ကို ယူသုံးမလား ရှာကြည့်ပြီးပြီ:
- [sjai013/unity-gameplay-ability-system](https://awesome.ecosyste.ms/projects/github.com%2Fsjai013%2Funity-gameplay-ability-system): MIT လိုင်စင်၊ ဒါပေမဲ့ archive လုပ်ထားလို့ ဆက်မပြင်တော့ဘူး။
- [Graypath](https://graypath.itch.io/unity-gameplayabilitysystem): Unity 6.1 မှာ စမ်းထားတယ်၊ ဆောက်နေဆဲ၊ လိုင်စင် ရှာမတွေ့။

နှစ်ခုလုံးက ကျွန်တော်တို့ရဲ့ montage၊ tag၊ debugger နဲ့ တွဲမထားဘူး။ ဒါကြောင့် ကိုယ်တိုင်ရေးဖို့ အကြံပြုတယ်။ UE_06 spec မရေးခင် design ကို ယှဉ်ကြည့်မယ်။

## ၅။ လိုင်စင် (တခြားသူကို ပေးမယ်ဆိုရင် အရေးကြီး)

- **Unreal ရဲ့ source ကို ဖတ်ပြီး လေ့လာလို့ရတယ်၊ ကူးလို့ မရဘူး။** [Epic ရဲ့ FAQ](https://www.unrealengine.com/en-US/faq?active) က ကိုယ့် product အတွက် ဖတ်ပြီး လေ့လာခွင့် ပေးတယ်။ ဒါပေမဲ့ code နည်းနည်းလေး ပါသွားရင်တောင် product တစ်ခုလုံး Unreal EULA အောက် ရောက်မယ်။
- အလုပ်လုပ်ပုံ: source ဖတ်ပြီး **သဘောတရားကို spec မှာ ကိုယ့်စကားနဲ့ ရေး**၊ code ကို spec ကနေပဲ ရေး။ တစ်ကြောင်းချင်း C# ဘာသာမပြန်ရ။
- ရှိပြီးသား code တွေက Unreal project ကနေ port လုပ်ထားတာမို့ UE_18 မှာ ဖိုင်တစ်ခုချင်း ပြန်စစ်မယ်။
- နာမည်မှာ Epic ရဲ့ `UE`၊ `Unreal` မပါအောင် **LazyDude** လို့ ပေးထားတယ် (user ရွေး၊ 2026-12-25)။ ကိုယ်တိုင်သုံးဖို့နဲ့ သူငယ်ချင်းတွေကို မျှပေးဖို့ပဲမို့ trademark မစစ်တော့ဘူး။
- Mannequin၊ animation၊ အသံ မပါရ။

## ၆။ အန္တရာယ်

- **Tool ချည်း ဆောက်ပြီး game မတိုးတာ။** ဒါကြောင့် module တစ်ခုပြီးတိုင်း game မှာ ချက်ချင်း သုံးမယ်။ မသုံးသေးတဲ့ module ကို အဆင့် ၄ နဲ့ ၅ မှာ ထားတယ်။
- **မလိုတဲ့ feature ပါလာတာ။** Unreal မှာ ရှိတိုင်း မထည့်ဘူး။ Spec မှာ "game ဘယ်နေရာက သုံးမလဲ" ကို ရေးမယ်။
- **Combat feel ပျက်တာ။** ရွှေ့တိုင်း playtest ၁၃ မျိုးကို အရင်ရလဒ်နဲ့ ယှဉ်မယ်။

## ၇။ အတည်ပြုရန်

1. အပေါ်က စာရင်းနဲ့ အစဉ်။
2. Package id: `com.lazydude.framework`။ နောက်မှပြောင်းရင် သုံးတဲ့ project တိုင်း ပြင်ရမယ်။

Spec များ: [UE_01](UE_01_Package_Foundation.md) · [UE_02](UE_02_Gameplay_Tags.md) · [UE_03](UE_03_Montages_And_Notifies.md) · [UE_04](UE_04_Motion_Warping.md) · [UE_05](UE_05_Locomotion_Kit.md) · [UE_06](UE_06_Attributes_And_Effects.md) · [UE_07](UE_07_Abilities.md) · [UE_08](UE_08_Gameplay_Cues.md) · [UE_09](UE_09_Gameplay_Debugger.md) · [UE_10](UE_10_Play_From_Here_And_Cheats.md) · [UE_11](UE_11_Data_Validation.md) · [UE_12](UE_12_Data_Tables.md) · [UE_13](UE_13_Paired_Animation.md) · [UE_14](UE_14_Environment_Query.md) · [UE_15](UE_15_Look_At.md) · [UE_16](UE_16_Physical_Animation.md) · [UE_17](UE_17_Rewind.md) · [UE_18](UE_18_Release.md) · [UE_19](UE_19_State_Tree.md) · [UE_20](UE_20_Perception.md) · [UE_21](UE_21_Time_Dilation.md) · [UE_22](UE_22_Save_Game.md) · [UE_23](UE_23_Gameplay_Messages.md) · [UE_24](UE_24_Chooser.md) · [UE_25](UE_25_Smart_Objects.md) · [UE_26](UE_26_Surfaces.md) · [UE_27](UE_27_Limb_IK.md) · [UE_28](UE_28_Attack_Tokens_And_Crowd_Ring.md) · [UE_29](UE_29_Moveset.md) · [UE_30](UE_30_Hand_Poses.md) · [UE_31](UE_31_Data_Catalog.md) · [UE_32](UE_32_Projectiles.md) · [UE_33](UE_33_Interactables.md) · [UE_34](UE_34_Saved_Assets.md) · [UE_35](UE_35_Camera_Shake_And_Rumble.md) · [UE_36](UE_36_Trunk_Balance.md) · [UE_37](UE_37_Paired_Contacts.md) · [UE_38](UE_38_Side_Choice.md) · [UE_39](UE_39_Hovering_Projectiles.md) · [UE_40](UE_40_Areas_And_Trails.md) · [UE_41](UE_41_Powers.md) · [UE_42](UE_42_Part_Labels.md) · [UE_43](UE_43_Combat_Moves.md) · [UE_44](UE_44_Moves_You_Can_See.md) · [UE_45](UE_45_Data_You_Can_See.md) · [UE_46](UE_46_Part_Pictures.md) · [UE_47](UE_47_Awareness.md) · [UE_48](UE_48_Fight_Phases.md)
