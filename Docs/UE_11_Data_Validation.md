# UE_11 Data Validation

**Tools > LazyDude > Data Validation**: prefab၊ data asset၊ ဖွင့်ထားတဲ့ scene အကုန်စစ်။ တစ်ချက်နှိပ်ရင် ပြ၊ နှစ်ချက်နှိပ်ရင် ဖွင့်။

- **Before Play Mode** ကို အမှန်ခြစ်ထားရင် အမှားရှိနေသမျှ Play မစဘူး။
- Command line: `-executeMethod LazyDude.EditorTools.DataValidation.RunFromCommandLine` (အမှားရှိရင် exit 1)။

| စည်းမျဉ်း | ဘယ်က |
|---|---|
| Script ပျောက်၊ reference ပျက်၊ prefab ပျောက်၊ class ပျောက် | ပါပြီးသား |
| `[Required]` field ဗလာ (Inspector မှာလည်း ပြ) | ပါပြီးသား |
| ဘယ်မှာမှ မကြေညာထားတဲ့ tag | Tags |
| Montage၊ effect၊ ability၊ cue၊ surface၊ chooser အမှား | module တစ်ခုချင်း |
| Game ရဲ့ စည်းမျဉ်း | `IValidated` (component / asset) ဒါမှမဟုတ် `ValidationRule` (editor) |

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| V1–V3 | Reference ပျက်၊ list ထဲက ဗလာ၊ ကိုယ်ပိုင်စည်းမျဉ်း၊ ကောင်းတဲ့ prefab | အောင် |
| V4 | ဒီ project: asset 26 ခုနဲ့ TestMap | 0.2 စက္ကန့်၊ အမှား 0 |
