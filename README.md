# Tom_MiniatureShop

## 톰의 이상한 미니어처 가게

VR 미니어처 수리 가게 게임입니다. 플레이어는 가게 주인 '톰'이 되어 가게 문을 열고, 손님이 맡긴 미니어처(성당 · 비행선 · 중세 마을)를 공구로 고친 뒤 하루 영업을 마칩니다.

| 항목 | 값 |
|---|---|
| Unity | **6000.3.21f1** |
| 렌더 파이프라인 | URP 17.3.0 |
| XR | XR Interaction Toolkit 3.3.2, OpenXR 1.16.1 |
| 기기 | Meta Quest 2 (PC Link) |
| 입력 | Input System 1.20.0 |
| 메인 씬 | `Assets/Scenes/MiniatureShop.unity` |

팀: 용성(가게 흐름·오프닝·손님·공구·자동 시연·통합), 태신(미니어처 수리 미션, `Assets/_Miniature/Taesin/`)

### 게임 흐름
오프닝(가게 밖) → 문 열고 입장 → 가게 오픈 준비 → 손님 1 성당 → 손님 2 비행선 → 손님 3 중세 마을 → 엔딩(가게 문 닫기)

---

## 필요한 에셋 (별도 임포트)

공개 저장소라서 Unity Asset Store 에셋은 저장소에 넣지 않았습니다(재배포 금지). 아래 에셋을 각자 Asset Store(Package Manager → My Assets)에서 받아 **같은 경로**로 임포트해야 씬이 제대로 보입니다.

| 임포트 후 경로 | Asset Store 이름 |
|---|---|
| `Assets/Factory Tools/` | Conveyor Works: Workshop Tools Pack |
| `Assets/Hodaart/` | Low Poly Character Collection 3 (Hodaart) |
| `Assets/Palmov Island/` | Low Poly Houses Free Pack, Low Poly Atmospheric Locations Pack (Palmov Island) |
| `Assets/SimplePoly City - Low Poly Assets/` | SimplePoly City - Low Poly Assets |
| `Assets/ToonyTinyPeople/` | Toony Tiny People (Toony Tiny Citizens / City / Zombies) |
| `Assets/ithappy/` | Cartoon City Free (ithappy) |
| `Assets/_Miniature/Taesin/ThirdParty/KnightStatue/` | Knight Statue (석상·방패 모델·재질·텍스처만 사용) |

팀 안에서 따로 전달받아야 하는 폴더 (위 에셋에서 뽑아 정리한 것):

- `Assets/_Miniature/Characters/Hodaart/`, `Hodaart_Medieval/`, `Toony_Medieval/`
- `Assets/_Miniature/Characters/Villagers/`
- `Assets/_Miniature/Taesin/Meshes/KnightStatue/` (Knight Statue를 자른 메시)
- `Assets/_Miniature/Taesin/Displays/Meshes/`, `Assets/_Miniature/Taesin/Town/Meshes/MED_Palmov.asset` (Palmov Island 메시를 합친 것)

저장소에 포함된 무료(CC0) 에셋: Quaternius, Kenney, Poly Haven, Quaternius Medieval Village MegaKit (Standard). 폰트: G마켓 산스.

---

## 받은 뒤 실행 방법

1. 저장소 받기
   ```
   git clone https://github.com/acet09/Tom_MiniatureShop.git
   ```
2. **Unity Hub → Add → 받은 폴더**를 선택해 Unity **6000.3.21f1** 로 엽니다. 처음 열 때는 `Library` 를 새로 만들어서 시간이 걸립니다.
3. 위 **필요한 에셋**을 같은 경로로 임포트하고, 팀에서 전달받은 폴더를 복사해 넣습니다.
4. `Assets/Scenes/MiniatureShop.unity` 를 열고 Play 합니다.
   - Quest 2: Meta Horizon Link로 연결한 뒤 Play 합니다.
   - 헤드셋 없이 시험: 씬의 `XR Device Simulator` 오브젝트를 켜고 Play 합니다. **F9** 를 누르면 자동 시연이 시작됩니다.

> 에셋을 임포트하기 전에 씬을 열면 분홍색 재질이나 Missing Prefab 이 보일 수 있습니다. 에셋을 임포트하면 정상으로 돌아옵니다.
