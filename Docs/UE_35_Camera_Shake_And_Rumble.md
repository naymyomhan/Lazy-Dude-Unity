# UE_35 Camera Shake နဲ့ Rumble

ထိချက်တစ်ချက် ဘယ်လောက်လေးလဲ ဆိုတာကို **ဘယ်သူမှ မရပ်ဘဲ** ခံစားရအောင်: မြင်ကွင်း တုန်၊ gamepad တုန်။ ကိုယ်က ယိုင်တာက `HitReaction` ([UE_16](UE_16_Physical_Animation.md))။

```csharp
camera.gameObject.AddComponent<CameraShake>().Owner = player.gameObject;   // ဒီ camera နဲ့ ကြည့်နေတဲ့သူ
player.gameObject.AddComponent<Rumble>();                                  // သူ့ gamepad

shake.Shake(0.35f, 0.18f);          // ဒီဂရီ၊ စက္ကန့်
rumble.Tremble(0.4f, 0.4f, 0.12f);  // လေးတဲ့ motor၊ ပေါ့တဲ့ motor၊ စက္ကန့်
```

Code နဲ့ ခေါ်စရာ မလိုသလောက်ပဲ။ **Gameplay Cue Library** ထဲက cue တစ်ခုမှာ **Shake** နဲ့ **Rumble** ကို အသံ၊ particle တို့ဘေး ထည့်ရုံ:

- **Who**: Target (အထိခံရသူ)၊ Instigator (ထိုးသူ)၊ Both၊ Near (အနီးက အားလုံး၊ **Fade** မီတာအလိုက် လျော့)။ ကိုယ်မပါတဲ့ ထိချက်ဆို camera မတုန်ဘူး။
- တန်ဖိုးတွေက `EffectContext.strength` ပေါ်က curve: cue တစ်ခုတည်းနဲ့ ပေါ့တာလည်း လေးတာလည်း ပြလို့ရတယ်။

### `CameraShake`

- **လှည့်ရုံပဲ၊ မရွှေ့ဘူး**။ ဒါကြောင့် နံရံထဲ မဝင်ဘူး။ နောက် frame မစခင် ပြန်လှည့်ထားတာမို့ camera ရွှေ့တဲ့ code၊ lock-on၊ ချိန်တဲ့ဘက် ဘာမှ မသိလိုက်ဘူး။
- ပထမတစ်ချက်က အပြည့်၊ ပြီးတော့ လျော့သွား။ ဘက်က တစ်ခါနဲ့တစ်ခါ မတူဘူး။
- အများကြီး တစ်ပြိုင်တည်းဆို **မပေါင်းဘူး**၊ အပြင်းဆုံးအထိပဲ။ Frame တစ်ခုတည်းမှာ စတာတွေက တစ်ခုတည်း။ `Limit` (1°) ကို ဘယ်တော့မှ မကျော်။ `Scale` 0 = ပိတ်။

### `Rumble`

- Motor တစ်ခုစီက အပြင်းဆုံးအတိုင်း၊ မပေါင်းဘူး။
- ခေတ္တရပ် (`timeScale` 0)၊ window ပြောင်း၊ component ပိတ်၊ Play ရပ်: **ချက်ချင်း ရပ်**။ Input System က ကိုယ်တိုင် မရပ်ပေးဘူး။
- Input System မရှိတဲ့ project မှာလည်း compile ဖြစ်တယ်၊ ဘာမှ မတုန်ရုံ။
- Keyboard သုံးနေချိန် မတုန်စေချင်ရင် `Scale` ကို 0 ထား။

အခြေခံတာ: [Unity Input System ရဲ့ rumble](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/Gamepad.html)၊ [XINPUT_VIBRATION](https://learn.microsoft.com/en-us/windows/win32/api/xinput/ns-xinput-xinput_vibration) (ဘယ်က လေး၊ ညာက ပေါ့)၊ [Xbox Accessibility Guideline 117](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/117) (တုန်တာကို လျှော့ / ပိတ်လို့ရရမယ်)။

| # | စမ်းတာ | ရလဒ် |
|---|---|---|
| F1 | ပြောတဲ့ ဒီဂရီအထိ၊ ပြောတဲ့ စက္ကန့်အတွင်း၊ 60 / 90 / 144 fps | အောင် |
| F2 | ၅ ခု တစ်ပြိုင်တည်း = အပြင်းဆုံး တစ်ခုစာ၊ `Limit` မကျော်၊ `Scale` 0 မှာ 0 | အောင် |
| F3 | Frame ကြားမှာ မူလဘက် ပြန်ရောက်၊ camera ကို လှည့်တဲ့သူက အမြဲမှန် | အောင် |
| F4 | Motor: အပြင်းဆုံးအတိုင်း၊ အချိန်မှန် ရပ်၊ ခေတ္တရပ် / window ပြောင်း / ပိတ် ချက်ချင်း 0 | အောင် |
| F5 | Cue: Target / Instigator / Both / Near မှန်သူပဲ ခံစားရ၊ ပြင်းရင် ပိုများ | အောင် |
