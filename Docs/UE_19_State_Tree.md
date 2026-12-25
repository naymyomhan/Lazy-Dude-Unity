# UE_19 State Tree

"ဘာလုပ်မလဲ" ကို code အစား data နဲ့။ **Create > LazyDude > State Tree**၊ ဖွင့်ရင် **State Tree window** ပေါ်တယ်။

- **State** တွေက အထပ်ထပ်။ အပေါ် state ဝင်ထားတုန်း အောက်က တစ်ခု ဝင်တယ်။ ဥပမာ `Combat / Chase`။
- **Enter When** (condition) ကိုက်တဲ့ ပထမဆုံး state ကို ဝင်။ `Random` ဆိုရင် weight နဲ့ ကျပန်း။
- **Do** (task) တွေက state ဝင်နေတုန်း run တယ်။ ပြီးရင် အောင် / မအောင် ပြောတယ်။
- **Then** (transition): ပြီးရင်၊ အောင်ရင်၊ မအောင်ရင်၊ အခြေအနေကိုက်တာနဲ့ (`As soon as`)၊ event tag လာရင်။

```csharp
[Serializable] public class RoarTask : StateTask
{
    protected override TaskResult OnEnter() => TaskResult.Running;
    protected override TaskResult OnTick(float dt) => done ? TaskResult.Succeeded : TaskResult.Running;
    protected override void OnExit() { }   // ပြတ်သွားရင်လည်း အမြဲခေါ်
}
```

| Class | အလုပ် |
|---|---|
| `StateTree` | Asset။ State တွေနဲ့ အမှားစစ်ချက် |
| `StateTreeInstance` | Character တစ်ကောင်စီရဲ့ မိတ္တူ။ Task တွေ မရောဘူး |
| `StateTreeRunner` | Character ပေါ်က component။ Debugger မှာ state နဲ့ နောက်ဆုံးပြောင်းလဲမှု ပြ |
| `IAgent` | Character က target၊ လမ်းလျှောက်၊ မျက်နှာမူ ကို ဒီ interface နဲ့ ပေး |
| `PathFollower` | NavMesh လမ်းအတိုင်း `IPathMover` ကို မောင်း |

Condition: Has Target, Target Distance, Tags, Attribute, Cooldown, Active Time, Chance, Any Of။
Task: Wait, Move, Face Target, Play Montage, Activate Ability, Give Tags, Use Smart Object။

**စည်းမျဉ်း:** တစ် tick မှာ (၁) ဖြတ်တဲ့ transition၊ အတွင်းကနေ အပြင် (၂) task (၃) ပြီးသွားတဲ့ transition။ Transition မကိုက်ရင် အပေါ် state ကို မေး၊ အဲ့ဒါမှမရှိရင် အစကပြန်။ ဝင်ပြီးသား အပေါ် state က ဆက် run တယ်။

**Window:** ဆွဲရွှေ့၊ Ctrl+D ပွား၊ Delete ဖျက်၊ F2 နာမည်၊ အားလုံး undo ရ။ Play Mode မှာ ရွေးထားတဲ့ ရန်သူရဲ့ state တွေ အစိမ်းရောင်။ Play Mode ထဲ ပြင်တာက tree အသစ်ပြန်စမှ သက်ရောက်တယ်။

**Game မှာ:** `EnemyBrain` အစား `Data/ST_Enemy.asset`။ အပြုအမူ အရင်အတိုင်း။

**ရွေးချယ်မှု:** Unity Behavior package အစား ကိုယ်ပိုင်ရေးတယ်။ P5_14 ရဲ့ ဖွင့်ထားတဲ့ မေးခွန်းကို ဒီမှာ ဖြေပြီး။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| T1–T2, T12 | ပထမဆုံးကိုက်တာ ဝင်၊ အောက်မှာ ဝင်လို့မရရင် ကျော်၊ ဘာမှမရရင် စောင့် | အောင် |
| T3–T8 | ဖြတ်၊ အောင် / မအောင်၊ အပေါ်ကိုမေး၊ အစကပြန်၊ Next State၊ event | အောင် |
| T9–T11 | Any / All task၊ ကျပန်း၊ subtree | အောင် |
| T13–T15 | မိတ္တူခွဲ၊ အမှားရှာ၊ cooldown | အောင် |
| E1–E5 | Window: ထည့်၊ ပွား၊ ဖျက်၊ ရွှေ့၊ undo | အောင် |
| W1 | အပေါက်ကို ကွေ့သွား | အောင် |
| Game | Playtest ၁၄ မျိုး | အရင်အတိုင်း |
