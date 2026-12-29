# UE_22 Save Game

```csharp
string problem = await SaveGame.Save("1", "Old Tower");   // null = အောင်မြင်
SaveGame.Load("1", out problem);                          // scene ပါ ဖွင့်ပေး
SaveGame.Set("Quest", quest);  SaveGame.Get<Quest>("Quest");   // game တစ်ခုလုံးရဲ့ တန်ဖိုး
```

- သိမ်းချင်တဲ့ object မှာ **`SavedObject`** တပ်။ ရှိ / မရှိ၊ ဖွင့် / ပိတ် ကို အလိုလို မှတ်တယ်။ Identity ကို editor က ပေးတယ်၊ copy ကူးရင် အသစ်ရတယ်။
- ကိုယ့် component မှာ **`ISaved<State>`** ရေး (`Save()` နဲ့ `Load(state)`)။ အသင့်ပါတာ: `SavedTransform`၊ `SavedAttributes` (HP)။
- Scene ပိတ်သွားလည်း state က `SaveGame.Current` ထဲ ကျန်တာမို့ ပြန်ဝင်ရင် အတူတူ။
- **Stays Gone** ပိတ်ထားရင် ဖျက်ခံရလည်း scene ပြန်ဖွင့်ချိန် အသစ်အတိုင်း ပြန်လာတယ် (ရန်သူ)။ နားတဲ့အခါ ရန်သူတွေ ပြန်ရှင်ဖို့ `SaveGame.Current.Remove(…)`။
- **`MarkGone()`**: ဖျက်လိုက်သလိုပဲ မှတ်ပြီး object ကိုတော့ scene ပိတ်တဲ့အထိ ထားတယ် (သတ်ပြီးသား boss ရဲ့ အလောင်း)။ Scene ပြန်ဖွင့်ရင် မရှိတော့ဘူး။
- ကစားရင်း `Instantiate` လုပ်တဲ့အရာတွေကို ဖန်တီးတဲ့ object က သိမ်းရမယ်၊ prefab ရဲ့ ID နဲ့ ([UE_34](UE_34_Saved_Assets.md))။

## ဖိုင် ဘယ်လိုလုံခြုံလဲ

ဖိုင်အသစ်ကို ဘေးမှာအရင်ရေး၊ disk ပေါ်ရောက်တဲ့အထိ flush လုပ်၊ ပြီးမှ [`File.Replace`](https://learn.microsoft.com/dotnet/api/system.io.file.replace) နဲ့ နေရာချင်းလဲ၊ အရင်ဖိုင်က backup ဖြစ်ကျန်တယ်။ ဒါကြောင့် ရေးနေတုန်း မီးပျက်လည်း အများဆုံး နောက်ဆုံး save တစ်ခုပဲ ဆုံးရှုံးတယ်။ Checksum နဲ့ ပျက်မပျက် စစ်၊ ပျက်ရင် backup ကို ဖွင့်တယ်။ ရေးတာက နောက်ကွယ်က thread မှာမို့ game မထစ်ဘူး။ [တူညီတဲ့နည်းကို ဒီမှာလည်း ရှင်းထားတယ်](https://uhiyama-lab.com/en/notes/unity/unity-save-data-versioning-migration/)။

## Version ပြောင်းရင်

- Field အသစ်ထည့်ရုံဆို ဘာမှမလုပ်ရ။ Save ဟောင်းမှာ မပါရင် initializer တန်ဖိုး ရတယ်။
- ပုံစံပြောင်းရင် `SaveGame.Version` ကို တိုးပြီး `AddUpgrade(1, data => …)` ရေး။ အဆင့်လိုက် run တယ်။
- Class နာမည်ပြောင်းရင် `SaveKey` မှာ နာမည်ဟောင်းကို ထား။

**Tools > LazyDude > Save Games:** save တွေရဲ့ အထဲက တန်ဖိုးအကုန် ကြည့်၊ ရှာ၊ ဖျက်၊ Play Mode မှာ save / load။ F4 cheat ထဲမှာလည်း ပါတယ်။

**Game မှာ:** checkpoint ရဲ့ မီး၊ ပြန်ရှင်မယ့်နေရာ၊ တစ်ခါပဲ ပေါ်တဲ့ ရန်သူ (`P5_17`)၊ ကိုင်ထားတဲ့ လက်နက် (`P5_32`)။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| S1 | Disk ကို သွားပြီး ပြန်လာ၊ scene ပိတ်ပြီး ပြန်ဖွင့် | အောင် |
| S2 | Game အသစ်စရင် အဟောင်းက မရောနှော | အောင် |
| S3 | ဖျက်ထား၊ ပိတ်ထား၊ ဖွင့်လိုက်တာ မှတ်မိ (Play Mode မှာ တွေ့ပြီး ပြင်ခဲ့) | အောင် |
| S4 | ဖိုင်ပျက်ရင် backup၊ နှစ်ခုလုံးပျက်ရင် ငြင်း၊ crash လက်ကျန် မထိခိုက် | အောင် |
| S5 | Version 1 ကနေ 3 အဆင့်လိုက်၊ အသစ်ကို game အဟောင်းက ငြင်း | အောင် |
| S6 | Save ၂၀ ဆက်တိုက် ဆိုရင် နောက်ဆုံးဟာ ကျန် | အောင် |
| S7 | Component တစ်ခု error တက်လည်း ကျန်တာ သိမ်း | အောင် |
| S8 | Identity တစ်ခုချင်းကွဲ၊ copy ကူးရင် အသစ်၊ undo ဆို မူလအတိုင်း၊ scene copy ကို Data Validation က ပြော | အောင် |
