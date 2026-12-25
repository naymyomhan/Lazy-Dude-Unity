# UE_02 Gameplay Tags

`State.Attacking.Heavy` လို အဆင့်ဆင့်နာမည်။ `State.Attacking` ရှိလားလို့ မေးရင် `Heavy` ကိုပါ တွေ့တယ်။

| Class | ဘာအတွက် |
|---|---|
| `GameplayTag` | Tag တစ်ခု။ `Matches` က မိဘကိုပါ ကိုက်တယ် |
| `GameplayTagContainer` | Inspector မှာ ရွေးထားတဲ့ tag အစု။ `HasTag`၊ `HasAny`၊ `HasAll` |
| `GameplayTagQuery` | "ဒါတွေအကုန် ရှိ၊ ဒါတွေထဲက တစ်ခုခုရှိ၊ ဒါတွေ မရှိရ" |
| `GameplayTagCounter` | Character ပေါ်က tag။ ပေးတဲ့သူအားလုံး ပြန်ယူမှ ပျောက်တယ်။ `Changed` event ပါတယ် |
| `GameplayTagLibrary` | Data ကပဲ သုံးတဲ့ tag စာရင်း (asset) |
| `[GameplayTagSource]` | Code က သုံးတဲ့ tag တွေကို static class တစ်ခုထဲ ရေးထားရင် စာရင်းထဲ အလိုလိုပေါ် |

**Window:** Tools > LazyDude > Gameplay Tags မှာ ထည့်၊ ရှင်းလင်းချက်ရေး၊ နာမည်ပြောင်း (scene၊ prefab၊ asset အကုန် လိုက်ပြောင်း)၊ ဘယ် asset တွေ သုံးထားလဲ ကြည့်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| G1 | ကလေးက မိဘနဲ့ ကိုက်၊ မိဘက ကလေးနဲ့ မကိုက်၊ `AttackingFast` က `Attacking` ရဲ့ ကလေး မဟုတ် | အောင် |
| G2 | နာမည်အမှားတွေ (`A..B`၊ အလွတ်၊ `1A`) ကို လက်မခံ | အောင် |
| G3 | Counter: ၂ ယောက်ပေးထားရင် ၁ ယောက်ပြန်ယူလည်း ကျန်၊ ပိုယူရင် error | အောင် |
| G4 | Query: all / any / none | အောင် |
| G5 | Asset အစစ်ပေါ်မှာ `State.Attacking` ကို နာမည်ပြောင်း | ကလေး `Heavy` ပါ လိုက်ပြောင်း၊ `AttackingFast` မထိ |
| G6 | Tag ရွေးတဲ့ field၊ စာရင်းထဲမရှိတဲ့ tag | လိမ္မော်ရောင်နဲ့ သတိပေး |
