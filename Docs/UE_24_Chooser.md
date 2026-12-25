# UE_24 Chooser

"ဒီအခြေအနေမှာ ဘာကိုသုံး" ကို `if` အစား ဇယားနဲ့။ **Create > LazyDude > Chooser**။

```csharp
var react = hitReacts.Choose(inputs.Set("HitAngle", angle));
montages.Play(react.Asset as MontageAsset, react.Name);
```

| Condition | ဘာစစ် |
|---|---|
| Number | အတိုင်းအတာ (Min ပါ၊ Max မပါ) |
| Direction | စက်ဝိုင်းရဲ့ အပိုင်း။ 180 ကို ဖြတ်လို့ရ |
| Yes No / Tags | ဟုတ် / မဟုတ်၊ character ရဲ့ tag |
| Nearest | တန်ဖိုး အနီးဆုံးအတန်း |
| Random | အလေးချိန်နဲ့ ကျပန်း၊ တစ်ခုတည်း နှစ်ခါဆက် မထွက် |

- ကိုက်တဲ့ **ပထမဆုံးအတန်း** ကို ယူတယ်။ ရလဒ်က တခြား chooser လည်း ဖြစ်လို့ရ။
- **Try It**: တန်ဖိုးထည့်ရင် ဘယ်အတန်းရွေးမလဲ လင်းပြ။ Play Mode မှာ တကယ်ရွေးတဲ့အတန်း လင်းပြ။

**Game မှာ:** hit reaction ရဲ့ ဘက်ရွေးတာ (`CH_HitReact_Player`, `CH_HitReact_Enemy`)။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| H1–H6 | ထောင့်အစွန်းများ၊ အစဉ်၊ အနီးဆုံး၊ ကျပန်း 4000 ကြိမ်၊ ဇယားထဲဇယား၊ အမှားများ | အောင် |
| H7 | Editor: အတန်းရွှေ့ / ထပ် / ဖျက် / undo | အကွက်တွေ အတန်းနဲ့ လိုက် |
