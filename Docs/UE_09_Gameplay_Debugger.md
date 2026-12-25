# UE_09 Gameplay Debugger

Play လုပ်နေတုန်း character က ဘာလုပ်နေလဲ ပြတယ်။

- **F1** ပြ / ဖျောက်၊ **F2** နောက် character၊ **F3** အပိုင်းတစ်ခုချင်း။
- **Tools > LazyDude > Gameplay Debugger** window: pause လုပ်ထားတုန်းလည်း ကြည့်လို့ရ၊ Scene view မှာလည်း ပုံဆွဲပေး။
- Editor နဲ့ development build မှာပဲ ရှိတယ်။
- ပြတာ: attribute၊ tag၊ effect (ကျန်ချိန်)၊ ability (ဘာလို့ မစနိုင်လဲ)၊ နောက်ဆုံးဖြစ်ခဲ့တာ၊ montage၊ enemy AI နဲ့ မြင်ကွင်း။

ကိုယ့် component ကို ထည့်ချင်ရင် `IDebugInfo` ကို implement လုပ်ရုံပဲ:

```csharp
void IDebugInfo.Describe(DebugPage page)
{
    page.Row("State", state);
    page.Circle(transform.position, radius, DebugPage.Warn);
}
```

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| D1 | ဗလာအုပ်စု မပြ | အောင် |
| D2 | Child object ပေါ်က အပိုင်းတွေ character တစ်ယောက်အောက် စု | အောင် |
| D3 | Play Mode မှာ overlay နဲ့ window၊ URP၊ error မရှိ | အောင် |
