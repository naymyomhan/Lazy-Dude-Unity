# UE_43 Combat Moves

**ပြဿနာ:** Moveset နဲ့ State Tree က package ထဲမှာ ရှိပေမဲ့ တကယ်တိုက်တဲ့ move တွေ (တိုက်၊ ကာ၊ ခုန်ရှောင်) ကို game တိုင်းက ကိုယ်တိုင် ရေးနေရတယ်။

**ဖြေရှင်းပုံ:** Move တွေက package ထဲမှာ၊ character က ဘာလုပ်နိုင်လဲကို interface နဲ့ မေးတယ်။ လိုတဲ့ interface ပဲ ဖြည့်ရတယ်။

| Move | Character ဆီက လိုတာ |
|---|---|
| `AttackMove` (combo ပါ)၊ `GetsTurnCondition` | `IAttacker` |
| `HopMove` | `IHopper` |
| `GuardMove`၊ `HoldGuardTask` | `IGuarder` |
| `AwaitOpeningMove`၊ `BidesItsTimeCondition` | `IPatient` (`Patience` က တွက်ပေးတယ်) |
| `ParryMove`၊ `CatchBreathMove`၊ `PowerUpMove` | `IParryAbility`၊ `ICatchBreathAbility`၊ `IPowerUpAbility` ကို ဖြည့်တဲ့ ability |

- **`AttackAsset`:** attack တစ်ခုရဲ့ အခြေခံ (montage၊ section၊ ပစ်မှတ်ဆီ ဘယ်လိုရောက်လဲ)။ Damage လို ကျန်တာကို game က ဆက်ခံပြီး ထည့်တယ်။
- **`HitSweeps`:** ဓား၊ လက်သီး၊ ခြေထောက်က frame နှစ်ခုကြားမှာပါ ဘာကို ထိသွားလဲ ရှာတယ်။ ထိရင် ဘာဖြစ်လဲကို game ရဲ့ `ISweepHandler` က ဆုံးဖြတ်တယ်။ ထပ်နေတဲ့ window တွေက ခုတ်ချက် တစ်ခုတည်း။
- Editor က prefab ကိုပဲ မေးတာမို့ `Lacks`၊ `LacksToHop`၊ `LacksToGuard` တွေက game မစခင်လည်း ဖြေနိုင်ရမယ်။

| စမ်းသပ်ချက် (`CombatMoveTests`၊ `HitSweepTests`) | ရလဒ် |
|---|---|
| အကွာအဝေးရောက်ရင် တိုက်၊ combo ဆက်၊ ပြီးရင် အလှည့် ပြန်ပေး | အောင် |
| ပစ်မှတ် ဝေးသွားရင်၊ ထိတာ များရင် combo ရပ် | အောင် |
| အလှည့်၊ token၊ နေရာ မရှိရင် မတိုက်၊ ဘာကြောင့်လဲ ပြော | အောင် |
| ခုန်ရှောင်: နေရာရှိတဲ့ဘက်ကို ပြောထားသလောက် | အောင် |
| ကာထား၊ တိုက်ချက်ကြားရင် အချိန် ပြန်စ | အောင် |
| Ability နဲ့ move: အစကနေ အဆုံး၊ ability မရှိရင် ပြော | အောင် |
| အခွင့်စောင့်: ဝေးကတိုက်တာ၊ ပစ်မှတ်မောနေတာ၊ စိတ်မရှည်တော့တာ | အောင် |
| Frame နှစ်ခုကြား မကျော်၊ ခုတ်ချက်တစ်ခု တစ်ခါပဲ ထိ၊ ရှောင်ပြီးမှ ထိနိုင် | အောင် |
