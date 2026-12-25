# UE_04 Motion Warping

Root motion ကို ကွေးပြီး window ပိတ်ချိန်မှာ character က target ဆီ အတိအကျ ရောက်အောင် လုပ်တယ်။

- Montage ထဲ **Motion Warping** window ထည့်ပြီး target နာမည်ပေး။
- Code က `warping.SetTarget("AttackTarget", position, rotation)`။ ရွေ့နေတဲ့ target ဆိုရင် object ကို ပေး။
- Target မပေးထားရင် clip အတိုင်း သွားတယ်။

| Setting | အဓိပ္ပာယ် |
|---|---|
| Translation | မြေပြင်ပေါ် ရွေ့တာကို ကွေး |
| Height | အမြင့်ကိုပါ (ခုန်တက်၊ ခုန်ချ)။ ဖွင့်ထားတုန်း gravity မသက်ရောက် |
| Rotation | Keep / Match Target / Face Target |
| Max Turn Rate | တစ်စက္ကန့် အများဆုံး လှည့်မယ့် ဒီဂရီ၊ 0 = အကန့်အသတ်မရှိ |
| Max Distance | Window တစ်ခု အများဆုံး သွားမယ့် မီတာ၊ 0 = အကန့်အသတ်မရှိ |
| Progress | ရှေ့တိုးတဲ့ curve (window ရဲ့ ဘယ်လောက်မှာ လမ်းရဲ့ ဘယ်လောက်)။ ဗလာဆို clip အတိုင်း |
| Climb | အမြင့်တက်တဲ့ curve၊ Height ဖွင့်မှ။ ဗလာဆို clip အတိုင်း |
| Arc | လမ်းအလယ်မှာ ဘယ်နှမီတာ ခုံးတက်မလဲ၊ Height ဖွင့်မှ။ ခုန်တာအတွက် |

Progress နဲ့ Climb နဲ့ဆို "နံရံအတိုင်း အရင်တက်၊ ပြီးမှ အနားသတ်ကို ကျော်" ဆိုတာ ရတယ်။ မရွေ့တဲ့ clip (pose တစ်ခုတည်း) နဲ့လည်း သုံးလို့ရတယ်။

**Montage Editor မှာ ကြည့်နည်း:** ပုံပေါ်က **Warp to Target** ကို ဖွင့်ပြီး ခရမ်းရောင် ကွင်းကို ဆွဲ။ မီးခိုးရောင်လမ်းက clip အတိုင်း၊ ခရမ်းရောင်က ကွေးပြီးသား။ Game နဲ့ code တစ်ခုတည်း သုံးထားတယ်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| W1 | Frame ၁ ခု၊ ၇ ခု၊ ၆၀ နဲ့ ဖွင့်လည်း target ကို ၁ mm အတွင်း ရောက် | အောင် |
| W2 | မရွေ့တဲ့ clip ကိုပါ target ဆီ ရောက်အောင် ပို့ | အောင် |
| W3 | Height ဖွင့်မှ အမြင့်ပြောင်း | အောင် |
| W4 | ရွေ့နေတဲ့ target ကို လိုက် | အောင် |
| W5 | Face Target၊ Keep၊ Max Turn Rate | အောင် |
| W6 | Max Distance ကို မကျော်၊ အရှိန်ပြောင်းတဲ့ clip မှာလည်း ပြည့်ပြည့်သွား | အောင် |
| W8 | Arc: အလယ်မှာ ခုံးပြီး target ပေါ် အတိအကျ ကျ၊ frame ၁ ခုနဲ့လည်း | အောင် |
| W9 | Progress / Climb curve အတိုင်း သွား၊ Max Distance ကို မကျော် | အောင် |
| W7 | Game: ခုတ်ချက်တွေက အရင်အကွာအဝေး (0.99 m) မှာပဲ ရပ် | အောင် |
