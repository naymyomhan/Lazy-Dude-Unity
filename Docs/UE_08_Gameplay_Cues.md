# UE_08 Gameplay Cues

Game စည်းမျဉ်းက tag ပဲ ပြောတယ် (`Cue.Hit.Flesh`)။ ဘာအသံ၊ ဘာ effect လဲဆိုတာ **Gameplay Cue Library** asset က ဆုံးဖြတ်တယ်။

- Instant effect: တစ်ခါ ပြ။ ကြာတဲ့ effect: ရှိနေသမျှ ပြ၊ ပြီးရင် ပိတ်။
- Library မှာ မရှိရင် အပေါ် tag ရဲ့ cue ကို သုံး (`Cue.Hit.Metal` → `Cue.Hit`)။
- ပါပြီးသား: Sound၊ Particle။ ကိုယ်ပိုင်လိုရင် `CueAction` ကို ဆက်ခံ။
- `OneShot` က အသံနဲ့ particle object တွေကို ပြန်သုံးလို့ တိုက်ခိုက်နေတုန်း garbage မဖြစ်။

**Game မှာ:** သွေးနဲ့ ဓားထိသံ (`CueLibrary.asset`)။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| C1 | Instant က တစ်ခါ၊ အပေါ် tag ကို သုံး | အောင် |
| C2 | ကြာတဲ့ effect၊ ခေတ္တရပ်ရင် cue လည်းရပ် | အောင် |
| C3 | Ability ပြီးရင် cue ပြီး | အောင် |
