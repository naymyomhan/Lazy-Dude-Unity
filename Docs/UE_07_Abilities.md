# UE_07 Gameplay Abilities

Character လုပ်နိုင်တာ တစ်ခုချင်း (ခုတ်၊ ရှောင်၊ ဆေးသောက်) ကို class တစ်ခုစီ။

```csharp
[CreateAssetMenu(menuName = "Game/Dodge")]
public class Dodge : GameplayAbility
{
    public MontageAsset montage;

    protected override void OnActivate()
    {
        if (!Commit()) { Cancel(); return; }          // stamina ပေး၊ cooldown စ
        Run(new PlayMontage(montage) { Completed = End, Interrupted = () => Cancel() });
    }
}
```

| Setting | အဓိပ္ပာယ် |
|---|---|
| This Ability Is | ကိုယ့် tag။ တခြားသူက ရှာ၊ ပိတ်၊ ဖျက်ဖို့ |
| Starts Only If | Character မှာ ရှိရမယ့် / မရှိရမယ့် tag |
| Also From | အပေါ်က အခြေအနေ မကိုက်ရင်တောင် စလို့ရသေးတဲ့ တခြား အခြေအနေများ။ ဥပမာ အားစုနေတုန်း လှိမ့်: ခုတ်ချက်က အဲဒီအချိန်မှာ tag ပေး၊ လှိမ့်တဲ့ ability က အဲဒီ tag ကို ဒီမှာ ရေးပြီး ခုတ်ချက်ကို Cancels နဲ့ ဖျက် |
| Character Has | လုပ်နေတုန်း ရထားတဲ့ tag |
| Cancels / Blocks | စရင် ဖျက်မယ့် ability / လုပ်နေတုန်း မစနိုင်တဲ့ ability |
| Cost / Cooldown | Effect asset။ **May Use the Rest** က stamina နည်းနည်းကျန်ရင်လည်း လုပ်ခွင့်ပေး (souls-like) |

**Task များ:** `PlayMontage`၊ `WaitEvent`၊ `WaitDelay`၊ `WaitTag`၊ `WaitAttribute`။ Ability ပြီးရင် task အကုန် အလိုလို ရပ်။

**Game မှာ:** ခုတ်၊ ရှောင်ကို ability ပြောင်းတာက **P5_09** (stamina စည်းမျဉ်းအသစ် ပါလို့ spec အတည်ပြုပြီးမှ)။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| A1–A4 | Tag၊ ပိတ်တာ၊ ဖျက်တာ၊ ဖျက်လို့မရတဲ့ အချိန် | အောင် |
| A5–A6 | Cost စစ်၊ ပေး၊ cooldown မျှသုံး | အောင် |
| A7–A10 | Event နဲ့စ၊ task များ၊ ခလုတ် | အောင် |
| A11–A13 | ပြန်စ၊ effect ကပေးတဲ့ ability၊ စတာနဲ့ပြီး | အောင် |
| A14 | Also From: အတန်းတစ်ခုလုံး ကိုက်မှ စ၊ အလွတ်အတန်းက ဘာမှ ခွင့်မပြု | အောင် |
