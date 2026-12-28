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
| `PathFollower` | NavMesh လမ်းအတိုင်း `IPathMover` ကို မောင်း။ `Steer` က လမ်းမရှာဘဲ ဘက်တစ်ဖက်ကို တည့်တည့်သွား |
| `ILinkCrosser` | NavMesh Link ပေါ်ရောက်ရင် ဘယ်လို ဖြတ်မလဲ။ Character ရဲ့ script မှာ `IPathMover` နဲ့ အတူ ထည့်ထားရင် `PathFollower` က link အစမှာ ရပ်ပြီး `Cross(ဒီကနေ၊ ဟိုကို)` လို့ ပြောတယ်။ `IsCrossing` ပြီးမှ ကျတဲ့နေရာကနေ လမ်းပြန်ရှာတယ်။ မထည့်ထားရင် အရင်အတိုင်း တည့်တည့် လျှောက် |
| `CircleTask` | Target ကို ကြည့်ရင်း အကွာတစ်ခုမှာ ပတ်။ Target မှာ [CrowdRing](UE_28_Attack_Tokens_And_Crowd_Ring.md) ရှိရင် ကိုယ့်နေရာကို ထိန်းပြီး ဘေးကလူနား မရောက်ခင် ပြန်လှည့်။ အကွာ လွတ်သွားရင် အလယ်အကွာကို ပြန်သွား (အစွန်းမှာ ကပ်မနေ)။ ဘက်တစ်ဖက်ကိုပဲ ဆက်သွား၊ အစွန်းက စက်ဝိုင်းကို ဖြတ်ရင် အစွန်းအတိုင်း ဆက်သွား (45° အထိ)၊ ရှေ့မှာ ပိတ်ပြီး တစ်ဖက်မှာ 2 m လွတ်မှ ပြောင်း။ Query နဲ့ မလုပ်တာက target ရွေ့တိုင်း အကောင်းဆုံးနေရာ ပြောင်းပြီး ဘယ်ညာ ခုန်မှာမို့ |

Condition: Has Target, Target Distance, Tags, Attribute, Cooldown, Active Time, Chance, Any Of။
Task: Wait, Look Around, Move, Face Target, Circle Target, Play Montage, Activate Ability, Give Tags, Use Smart Object။

**Look Around (v0.14.0):** ရပ်ပြီး ဘေးတစ်ဖက်စီကို လှည့်ကြည့်တယ်။ `Looks` က ဘယ်နှစ်ခါ၊ `Angle` က ဘယ်လောက်လှည့်၊ `Seconds` က တစ်ခါမှာ ဘယ်လောက်ကြာ။ ဘာမြင်လဲက character ရဲ့ အာရုံ (`Senses`) အလုပ်။ မလှည့်နိုင်ရင် 2 s အကြာမှာ ဆက်သွားတယ်။

**စည်းမျဉ်း:** တစ် tick မှာ (၁) ဖြတ်တဲ့ transition၊ အတွင်းကနေ အပြင် (၂) task (၃) ပြီးသွားတဲ့ transition။ Transition မကိုက်ရင် အပေါ် state ကို မေး၊ အဲ့ဒါမှမရှိရင် အစကပြန်။ ဝင်ပြီးသား အပေါ် state က ဆက် run တယ်။

**Window:** ဆွဲရွှေ့၊ Ctrl+D ပွား၊ Delete ဖျက်၊ F2 နာမည်၊ အားလုံး undo ရ။ Play Mode မှာ ရွေးထားတဲ့ ရန်သူရဲ့ state တွေ အစိမ်းရောင်။ Play Mode ထဲ ပြင်တာက tree အသစ်ပြန်စမှ သက်ရောက်တယ်။

**Game မှာ:** `EnemyBrain` အစား `Data/ST_Enemy.asset`။ အပြုအမူ အရင်အတိုင်း။

**Link ကို ဘယ်လို သိလဲ:** Unity ရဲ့ `NavMeshPath.corners` က ဘယ်အပိုင်းက link လဲ မပြောဘူး။ `PathFollower.IsLink` က `NavMesh.Raycast` နဲ့ လိုက်ပြီး ရှေ့မှာ မြေပြင် မရှိတော့ရင် link လို့ ယူတယ်။ အစွန်းအတိုင်း ပွတ်သွားတဲ့ လမ်းမှာ ray က ခဏခဏ ရပ်လို့၊ ရှေ့ 0.1 m မှာ မြေပြင် ရှိသေးရင် ဆက်လိုက်တယ်။

**ရွေးချယ်မှု:** Unity Behavior package အစား ကိုယ်ပိုင်ရေးတယ်။ P5_14 ရဲ့ ဖွင့်ထားတဲ့ မေးခွန်းကို ဒီမှာ ဖြေပြီး။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| T1–T2, T12 | ပထမဆုံးကိုက်တာ ဝင်၊ အောက်မှာ ဝင်လို့မရရင် ကျော်၊ ဘာမှမရရင် စောင့် | အောင် |
| T3–T8 | ဖြတ်၊ အောင် / မအောင်၊ အပေါ်ကိုမေး၊ အစကပြန်၊ Next State၊ event | အောင် |
| T9–T11 | Any / All task၊ ကျပန်း၊ subtree | အောင် |
| T13–T16 | မိတ္တူခွဲ၊ အမှားရှာ၊ cooldown၊ ရပ်ပြီး ပြန်စရင် cooldown ဆက်ရေတွက် | အောင် |
| E1–E5 | Window: ထည့်၊ ပွား၊ ဖျက်၊ ရွှေ့၊ undo | အောင် |
| W1 | အပေါက်ကို ကွေ့သွား | အောင် |
| W2 | Circle Target: နီး / မှန် / ဝေး ကနေစပြီး အကွာထိန်း၊ ဘက်မပြောင်းဘဲ ပတ် | အောင် |
| W3 | အစွန်းမှာ ဘက်ပြောင်း၊ ပလက်ဖောင်းငယ်ပေါ်မှာ အစွန်းအတိုင်း တစ်ပတ်ပြည့် ပတ်၊ ကျဉ်းတဲ့နေရာမှာ ဘယ်ညာ တုန်မနေ | အောင် |
| W4 | နေရာမရှိရင် ရပ်ကြည့် | အောင် |
| W5 | Link: အစမှာ ရပ်ပြီး ကိုယ်လုံးကို လွှဲပေး၊ မအားသေးရင် စောင့်မေး၊ ဖြတ်နေတုန်း မလျှောက်၊ ပြီးရင် လမ်းပြန်ရှာ (ဖြတ်နေတုန်း ပန်းတိုင် ပြောင်းလည်း ရ) | အောင် |
| W6 | Link နဲ့ မြေပြင် ခွဲ: ကျပန်းမြေပုံ ၁၂ ခုက လမ်းတွေမှာ မြေပြင်ကို link လို့ မမှား၊ ခေါင်မိုးကနေ အောက်ထပ်ကို မှန် | အောင် |
| W7 | Look Around: ဘယ်ညာ တစ်လှည့်စီ၊ အကြိမ်နဲ့ အချိန် မှန်၊ မလှည့်နိုင်လည်း ပြီး | အောင် |
| Game | Playtest ၁၄ မျိုး | အရင်အတိုင်း |
