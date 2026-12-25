# UE_06 Attributes & Gameplay Effects

Character ရဲ့ ကိန်းဂဏန်း (attribute) နဲ့ အဲဒါကို ပြောင်းတဲ့ data (effect)။

**ရှိပြီးသား နှိုင်းယှဉ်ချက်:** Unity မှာ ကိုယ်ပိုင် GAS မရှိဘူး။ Community project တွေက ကျွန်တော်တို့ရဲ့ tag၊ montage၊ debugger နဲ့ မတွဲထားလို့ ကိုယ်တိုင် ရေးတယ် (Plan ရဲ့ အပိုင်း ၄)။ Single-player မို့ network prediction မပါဘူး။

| Class | ဘာအတွက် |
|---|---|
| `AttributeSet` | Attribute အုပ်စု။ Game က ဆက်ခံပြီး `AttributeValue` field တွေ ထည့်၊ ကန့်သတ်ချက် ရေး |
| `AttributeValue` | **Base** (အမြဲ) နဲ့ **Current** (effect တွေ ပေါင်းပြီး)။ `Changed` event |
| `GameplayEffect` | Data asset။ Instant / Has Duration / Infinite၊ period၊ tag၊ stack |
| `EffectMagnitude` | ဂဏန်း ဘယ်ကရလဲ: ဂဏန်းသေ၊ level curve၊ attribute၊ code ကပေး (tag)၊ ကိုယ်ပိုင် class |
| `EffectCalculation` | ဂဏန်းအများကြီး သုံးတဲ့ တွက်ချက်မှု (damage) |
| `AbilitySystemComponent` | Character ပေါ်တင်။ `ApplyToSelf`၊ `MakeSpec`၊ `RemoveEffects` |

**တွက်တဲ့အစဉ်:** ((Base + Add) × Multiply ÷ Divide) × Multiply Compound + Add Final။ Multiply က ၁.၂ နဲ့ ၁.၃ ကို ၁.၅ ပေါင်း၊ Compound က ၁.၅၆ မြှောက်။ Override ရှိရင် အဲဒါပဲ။

**Game မှာ:** `CombatAttributes` ကို `CombatSet` နဲ့ အစားထိုး။ ဓားထိရင် `GE_WeaponHit` က damage ပေးပြီး သွေးနဲ့ အသံ cue ပြတယ်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| E1–E3 | Instant က Base ပြောင်း၊ ကြာတာက Current ပဲ၊ တွက်တဲ့ အစဉ် | အောင် |
| E4–E5 | FPS ဘယ်လောက်ဖြစ်ဖြစ် ကြာချိန်နဲ့ period အကြိမ်ရေ မှန် | အောင် |
| E6–E11 | Tag ပေး/ယူ၊ လိုအပ်တဲ့ tag၊ ခေတ္တရပ်၊ ဖယ်၊ ကာ (immunity) | အောင် |
| E12–E14 | Stack: ကန့်သတ်၊ တစ်ခုချင်းလျော့၊ ကျော်ရင် တခြား effect | အောင် |
| E15–E16 | Snapshot နဲ့ လိုက်ပြောင်း၊ ကိုယ့်ကိုယ်ကိုယ် ရည်ညွှန်းလည်း မရပ်တန့် | အောင် |
| E17–E20 | Damage တွက်ချက်၊ မပေးထားတဲ့ ဂဏန်းကို error ပြ၊ event တစ်ခါပဲ | အောင် |
| E21 | Game: playtest ၁၃ မျိုး | အရင်အတိုင်း |
