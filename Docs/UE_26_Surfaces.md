# UE_26 Surface Types

`SurfaceLibrary` က ဘာက ဘာနဲ့လုပ်ထားလဲ သိတယ်။ Cue တစ်ခုကို မျက်နှာပြင်အလိုက် အသံ၊ effect ခွဲပေးလို့ရတယ်။

**ရှာတဲ့အစဉ်:** `SurfaceOverride` component → collider ရဲ့ physics material → terrain ရဲ့ layer → မူလ (Earth)။

**သစ်သားခြေသံ ထည့်နည်း:**

1. `SurfaceLibrary` မှာ Surface.Wood ရဲ့ Physics Materials ထဲ သစ်သား physics material ကို ထည့်ပါ။
2. `CueLibrary` မှာ **+ Cue** ကို နှိပ်ပါ။
3. Cue နေရာမှာ Cue.Footstep၊ On Surface နေရာမှာ Surface.Wood ကို ရွေးပါ။
4. **+ Sound, Particles…** ကနေ Sound Cue ထည့်ပြီး အသံဖိုင်များ ရွေးပါ။

**Game မှာ:** ခြေသံ၊ ဓားခုတ်သံ၊ ဓားထိသံ အကုန် cue ဖြစ်သွားပြီး `SoundBank` ကို ဖယ်လိုက်ပြီ။ Montage ထဲမှာ **Cue** event ကို သုံး။ အသံဖိုင် အသစ် မရှိသေးလို့ ခြေသံက တစ်မျိုးတည်းပဲ ကြားရဦးမယ်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| S1–S2 | Collider၊ override၊ terrain layer၊ လေထဲ | အောင် |
| S3 | မျက်နှာပြင်အလိုက် cue၊ အပေါ် tag ကို ပြန်သုံး | အောင် |
| S4 | Playtest ၁၄ မျိုး | အရင်အတိုင်း |
