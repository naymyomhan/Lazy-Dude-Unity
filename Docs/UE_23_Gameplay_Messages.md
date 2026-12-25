# UE_23 Gameplay Messages

ပို့သူနဲ့ နားထောင်သူ မသိကြဘဲ tag နဲ့ ဆက်သွယ်။ Boss သေရင် health bar၊ music၊ quest တစ်ခုချင်း ကိုယ့်ဟာကိုယ် ကြား။

```csharp
GameplayMessages.Send(GameTags.BossDied, new BossDied { boss = this });
GameplayMessages.Listen<BossDied>(this, GameTags.BossDied, m => music.FadeOut());
```

- `Message.Boss` ကို နားထောင်ရင် `Message.Boss.Died` ပါ ကြား။
- Owner ပျက်ရင် နားထောင်တာ အလိုလို ရပ်။
- နားထောင်သူတစ်ယောက် error တက်လည်း ကျန်သူတွေ ကြားရ။ Type မတူရင် ရှင်းပြတဲ့ error။

Game မှာ သုံးစရာ boss / quest မရှိသေးလို့ မထည့်ထားဘူး။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| M1–M4 | အပေါ် tag၊ ရပ်တာ၊ ပို့နေတုန်း ပြောင်းတာ၊ error | အောင် |
