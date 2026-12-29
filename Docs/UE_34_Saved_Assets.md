# UE_34 Saved Assets

Save file က စာသားပဲမို့ prefab (သို့) ScriptableObject ကို မသိမ်းနိုင်ဘူး၊ **ID** ကိုပဲ သိမ်းနိုင်တယ်။ ဒါပေမဲ့ build ထဲမှာ Unity က ID ကနေ asset ကို ရှာမပေးဘူး။ **`SavedAssets`** က အဲ့ဒီ စာရင်းပါ: ID ပေးရင် asset ပြန်ရတယ်။

```csharp
public class Weapon : MonoBehaviour, ISavedAsset { }     // ဒါကို save ထဲ ထည့်လို့ရတယ်

mine.weapon = savedAssets.IdOf(weaponPrefab);            // save ထဲ ရေး
var weapon = savedAssets.Make<Weapon>(mine.weapon, place, rotation);   // ကမ္ဘာအသစ်မှာ ပြန်လုပ်၊ မရှိတော့ရင် null
```

- `ISavedAsset` ကို ScriptableObject (သို့) prefab ရဲ့ အပေါ်ဆုံးက component မှာ တပ်။
- စာရင်းကို **Create > LazyDude > Saved Assets** နဲ့ တစ်ခါ လုပ်။ အထဲက အရာတွေကို **editor က အလိုလို ဖြည့်**တယ်: လုပ်၊ copy ကူး၊ ဖျက်၊ git ကနေ ဝင်လာတဲ့အခါတိုင်း။
- ရှိပြီးသား class မှာ `ISavedAsset` ကို နောက်မှ ထည့်ရင် asset ဖိုင်တွေ မပြောင်းလို့ စာရင်းက မသိဘူး။ စာရင်းရဲ့ Inspector ထဲက **Fill Again** ကို တစ်ခါ နှိပ် (မနှိပ်ရင် Data Validation က ပြောတယ်)။
- Scene ထဲက `ISavedAsset` က prefab တစ်ခုရဲ့ မိတ္တူ ဖြစ်ရမယ်။ မဟုတ်ရင် save က နာမည်မခေါ်နိုင်လို့ Data Validation က ပြောတယ်။
- ID က Unity ရဲ့ GUID ([`.meta` ထဲမှာ ရှိတယ်](https://docs.unity3d.com/Manual/AssetMetadata.html))။ နာမည်ပြောင်း၊ folder ရွှေ့လည်း မပြောင်းဘူး၊ copy ကူးရင် အသစ်ရတယ်။
- `SavedObject.Prefab`: scene ထဲက အရာက ဘယ် prefab ကလဲ။ Editor က ID နဲ့အတူ ရေးပေးတယ်၊ `Make` နဲ့ လုပ်တဲ့အရာမှာလည်း ပါတယ်။
- ကစားရင်း လုပ်တဲ့အရာမှာ ID မရှိဘူး၊ ဒါက အမှားမဟုတ်ဘူး: လုပ်တဲ့သူက `Prefab` ကို မှတ်ပြီး ပြန်လုပ်ရတယ်။ Scene နဲ့အတူ ပါလာပြီး ID မရှိတာကိုပဲ Console က error ပြတယ် (scene ကို save လုပ်ရင် ရတယ်)။
- **Save Games** window က ID အစား asset ရဲ့ နာမည်ကို ပြတယ်။

**ကန့်သတ်ချက်:** စာရင်းထဲက asset အကုန် memory ထဲ ရှိတယ်။ များလာရင် စာရင်းရဲ့ အတွင်းကိုပဲ Addressables နဲ့ လဲလို့ရတယ်၊ ID က အတူတူမို့ save ဟောင်းတွေ ဆက်သုံးလို့ရတယ်။

**Game မှာ:** player ကိုင်ထားတဲ့ လက်နက်နဲ့ ချထားခဲ့တဲ့ လက်နက် (`P5_32`)။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| A1 | စာရင်းအသစ်က ရှိသမျှကို သိ၊ disk ပေါ်မှာလည်း ပြည့်စုံ | အောင် |
| A2 | Asset ကနေ ID၊ ID ကနေ asset / component။ မသိတဲ့ ID ဆို null၊ error မတက် | အောင် |
| A3 | နာမည်ပြောင်း၊ ရွှေ့: ID အတူတူ။ Copy: ID အသစ် | အောင် |
| A4 | ဖျက်၊ (သို့) `ISavedAsset` ဖြုတ်: စာရင်းကနေ ထွက် | အောင် |
| A5 | Scene ထဲက အရာနဲ့ ကစားရင်း လုပ်တဲ့အရာ: ဘယ် prefab ကလဲ သိ၊ prefab ကို ဖြည်လိုက်ရင် ID ပျောက် | အောင် |
| A6 | စာရင်းမှာ လိုနေရင် / စာရင်း မရှိရင် Data Validation က ပြော | အောင် |
