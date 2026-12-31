# UE_42 Part Labels

**ပြဿနာ:** Game တစ်ခုရဲ့ အတုံးတွေ (move၊ condition၊ montage window၊ တန်ဖိုး) များလာရင် ဘယ်ဟာက ဘာလဲ၊ ဘယ်သူက သုံးလဲ၊ package ထဲကလား project ထဲမှာ ရေးထားတာလား မသိတော့ဘူး။ ရွေးတဲ့ menu မှာလည်း class နာမည်ပဲ ပေါ်တယ်။

**ဖြေရှင်းပုံ:**

- **Part Labels** (`PartLabels`) asset: အုပ်စု၊ နံပါတ်၊ နာမည်၊ ရှင်းလင်းချက်၊ ဘယ် class (သို့) ဘယ်တန်ဖိုးနဲ့ သိမလဲ။ Project က ပိုင်တယ်၊ package ထဲမှာ ဘာနံပါတ်မှ မပါဘူး။ Editor assembly ထဲမှာမို့ build ထဲ မပါဘူး။
- တန်ဖိုး စစ်နည်း ၃ မျိုး: **Is Set**၊ **Is**၊ **Is Not** (`PartTest`)။
- ဘယ်ကလာလဲကို class ရဲ့ assembly က ပြောတယ် (`PartTypes.OriginOf`)၊ လူက ရေးစရာမလို။
- **Parts** window (Tools > LazyDude > Parts): စာရင်း၊ ရှာ၊ အုပ်စု / မူရင်း အလိုက် ဖျောက်၊ ဘယ်သူ ဘယ်နေရာမှာ သုံးလဲ၊ နှိပ်ရင် အဲ့နေရာ ပွင့်။ Data Catalog ရဲ့ entry တွေကနေ data ကို တိုက်ရိုက် ဖတ်တယ်။ Moveset မှာ တကယ်ရွေးတဲ့ move တွေ၊ attack မှာ သူကစားတဲ့ section တွေပဲ ရေတွက်တယ် (`PartSource`)။
- **ရွေးတဲ့ menu** (`PartPicker`): ရှာလို့ရ၊ အုပ်စုခွဲ၊ နံပါတ်၊ မူရင်း၊ ရှင်းလင်းချက်။ `[SubclassPicker]`၊ card စာရင်း၊ Moveset ရဲ့ + Move၊ Montage ရဲ့ Add Event အကုန်မှာ။
- Data Validation: နံပါတ်ထပ်တာ၊ မရှိတော့တဲ့ class / တန်ဖိုး၊ **Kinds** ထဲက နံပါတ်မတပ်ရသေးတဲ့ class ကို ပြောတယ်။

Label asset မရှိတဲ့ project မှာ အရင်လို class နာမည်နဲ့ပဲ ပေါ်တယ်။

| စမ်းသပ်ချက် (`PartTests`) | ရလဒ် |
|---|---|
| Class ရဲ့ နံပါတ်၊ base class နဲ့ ရေးထားရင် ဆင်းသက်လာတာတွေပါ | အောင် |
| မူရင်း: package / project | အောင် |
| တန်ဖိုး: ဗလာ မရေတွက်၊ tag၊ flags၊ enum | အောင် |
| မရွေးတဲ့ move၊ ပိတ်ထားတဲ့ situation မရေတွက်၊ အမွေရတာ ရေတွက် | အောင် |
| တခြား entry က နယ်နိမိတ် | အောင် |
| အမှားတွေ၊ နံပါတ်မတပ်ရသေးတာကို ပြော | အောင် |
| Menu: နာမည်၊ နံပါတ်၊ ရှင်းလင်းချက်၊ class နာမည်နဲ့ ရှာ | အောင် |
| Label မရှိရင် အရင်အတိုင်း | အောင် |
| Window: စာရင်း၊ ရှာ | အောင် |
