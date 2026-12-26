# UE_21 Per-Character Time

| Class | ဘာအတွက် |
|---|---|
| `ActorClock` | Character တစ်ယောက်ရဲ့ အချိန်။ `clock.Slow(0f, 0.08f)` က hit stop |
| `WorldClock` | ကမ္ဘာတစ်ခုလုံး။ `WorldClock.Slow(0.2f, 1f)`၊ `WorldClock.Paused` |

- Animation၊ montage၊ ရွေ့လျားမှု၊ effect၊ particle အကုန် တူညီစွာ နှေးတယ်။
- `clock.KeepNormalSpeed(true)`: ကမ္ဘာနှေးနေတုန်း ဒီ character ပဲ ပုံမှန် (**SA_01** perfect dodge)။
- တစ်ပြိုင်တည်း အကြောင်းရင်းများရင် အနှေးဆုံးတစ်ခုပဲ ရေတွက်တယ်။ Hit stop နှစ်ခု ဆင့်လည်း ပိုမနှေး။
- ကိုယ့် code မှာ `Time.deltaTime` အစား `clock.DeltaTime`၊ `Time.time` အစား `clock.Now` သုံး။
- `Time.timeScale` ကို တခြားနေရာက မပြောင်းရ။ `WorldClock` က ပိုင်တယ်။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| T1–T4 | အချိန်ကုန်၊ ဆင့်တာ၊ ပုံမှန်ကို ချောချောပြန်၊ ရပ် | အောင် |
| T5 | ကမ္ဘာ 0.1၊ pause၊ ပုံမှန်ပြန် တစ်လျှောက် `KeepNormalSpeed` character ရဲ့ frame တိုင်း | အမြဲ 20 ms (အရင်က ပထမ frame 200 ms) |
| C1 | Enemy ခုတ်နေတုန်း 0.25 | Montage 0.400 → 0.100 စက္ကန့် |
| C2 | Player ပြေးနေတုန်း 0.25 | 1.75 m → 0.44 m၊ ခြေလှမ်း 0.160 → 0.040 |
| C3 | ခုတ်နေတုန်း ရပ် 0 | လက် 0.00 mm ရွေ့၊ ပြီးရင် ဆက်ခုတ်ပြီး ထိ |
| C3b | Clip ပြောင်းလက်စမှာ ရပ် 0 (v0.2.1) | Pose 0.0 mm ရွေ့ (အရင်က clip ရဲ့ pose ပေါ်လာပြီး ခုန်)။ ပြန်လှုပ်မှ ဆက်ပြောင်း |
| C4 | ကမ္ဘာ 0.2၊ player ပုံမှန် | Player 1.75 m၊ enemy montage 0.100 စက္ကန့် |
| C5 | Pause | 0 စက္ကန့် |

Unity က `timeScale` အသစ်ကို [နောက် frame မှ](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-timeScale.html) သုံးတယ်။ ဒါကြောင့် `KeepNormalSpeed` က ဒီ frame ကို တကယ်တွက်ခဲ့တဲ့ speed (`WorldClock.FrameScale`) နဲ့ ပြန်စားတယ်၊ တောင်းထားတဲ့ speed အသစ်နဲ့ မဟုတ်ဘူး။ ကမ္ဘာ 0 ဒါမှမဟုတ် pause မှာတော့ ဒီ character လည်း ရပ်တယ်။

C1 က C5 ကို playtest `Clocks` နဲ့ စမ်းတယ်။ Hit stop ကို game မှာ ထည့်တာက P5_07။
