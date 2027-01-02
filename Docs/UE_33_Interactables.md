# UE_33 Interactables

Level ထဲမှာ ခလုတ်တစ်ခုနဲ့ သုံးလို့ရတဲ့ အရာ: တံခါး၊ မောင်းတံ၊ နားတဲ့နေရာ။ သူက **event တစ်ခု ပို့ရုံပဲ**၊ တကယ်လုပ်တာက သုံးတဲ့ ဇာတ်ကောင်ရဲ့ **ability**။ ဒါကြောင့် အရာအသစ် ထည့်ရင် class အသစ် မလိုဘူး၊ prefab ပဲ လိုတယ်။

```csharp
var thing = Interactable.FindFor(abilities);      // အနီးဆုံး၊ အခု သုံးလို့ရမယ့်အရာ (စာတန်းပြဖို့)
if (thing && !thing.Use(abilities))               // event ပို့၊ ability စ
    ShowWhyNot(thing.Refusal);                    // ဥပမာ "Enemies are near"
```

- Inspector မှာ: ဖတ်ရမယ့်စာ (**Words**)၊ ပို့မယ့် event (**Sends**)၊ အကွာအဝေး (**Reach**)၊ အပေါ်အောက် ဘယ်လောက်ကွာလို့ရလဲ (**Height**)၊ ဘယ်သူ သုံးလို့ရလဲ (**Users**၊ tag နဲ့)၊ ငြင်းရင် ပြမယ့်စာ (**Refusal**)။
- Ability မှာ အဲ့ဒီ event ကို **Triggers** ထဲ ထည့်။ ဘယ်အရာက ခေါ်တာလဲ: `TriggerEvent.data`။
- အဲ့ဒီ event အတွက် ability မရှိတဲ့၊ (သို့) အခု စလို့မရတဲ့ ဇာတ်ကောင်က သတိမထားမိဘူး၊ စာတန်းလည်း မပေါ်ဘူး။
- Script က ပိတ်ထားလို့ရတယ်: `Lock("It does not open")`၊ `Unlock()`။ ပိတ်ထားတုန်း တွေ့တယ်၊ ဘယ်သူမှ သုံးလို့မရ၊ `Refusal` က အဲ့ဒီစာ။ ဥပမာ boss ကို မနိုင်ခင် တံခါး။
- `AbilitySystemComponent.CanTrigger(tag)`: ဒီ event ပို့ရင် ability တစ်ခုခု အခု စမလား။
- Smart Object (UE_25) နဲ့ ကွာတာ: Smart Object က AI ကြိုမှာပြီး သွားသုံးဖို့၊ ဒါက player ခလုတ်နှိပ်ဖို့။

**Game မှာ:** checkpoint (`Checkpoint.prefab`) က ဒါနဲ့ နားတယ်။ ရန်သူ လိုက်နေရင် **Users** က ငြင်း။ ကြမ်းပေါ်က လက်နက်ကိုလည်း ဒါနဲ့ ကောက်တယ်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| N1 | အကွာအဝေး၊ အပေါ်အောက်၊ ၂ ခုဆို အနီးဆုံး | အောင် |
| N2 | Ability မရှိ / အခု စမရ: မတွေ့ | အောင် |
| N3 | Users ငြင်း: တွေ့တယ်၊ ဒါပေမဲ့ event မပို့ | အောင် |
| N4 | သုံးရင် ability စ၊ `TriggerEvent.data` က အဲ့ဒီအရာ | အောင် |
| N6 | `Lock`: တွေ့တယ်၊ စာပြောင်း၊ သုံးမရ။ `Unlock` ဆို ပြန်ရ | အောင် |
| N5 | ပိတ်ထား / ဖျက်ပြီး: မတွေ့၊ data မပြည့်စုံရင် Data Validation က ပြော | အောင် |
