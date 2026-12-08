# 태신 영역 — 미니어처 담당

이 폴더(`Assets/_Miniature/Taesin/`)와 `Assets/_Miniature/Prefabs/P_TownA.prefab` 은 **태신만** 고칩니다.
용성은 여기 파일을 고치지 않고, 태신은 씬(`MiniatureShop.unity`)을 저장하지 않습니다.

## 내 파일
| 무엇 | 위치 |
|---|---|
| ① 중세 마을 모형 (작업대 1/40 + 실제 크기 공용) | `Prefabs/P_TownA.prefab` |
| 중세 마을 미션 묶음 (#1 다리 · #2 촌장 · #3 조각상 · #4 시계탑) | `Taesin/Missions/P_W1_Missions.prefab` |
| (보관용, 기획안 v3 에서 흐름 제외) 증기·미래 도시 | `Taesin/Worlds/`, `P_W2/W3_Missions.prefab` |
| 미션 스크립트 | `Taesin/Scripts/` (namespace `Miniature.Missions`) |
| 미션용 모델·머티리얼·사운드 | `Taesin/` 아래 아무 폴더나 새로 만들어서 |

## 작업 방법 (씬 저장 없이)
1. Project 창에서 `P_Wn_Missions.prefab` 더블클릭 → 프리팹 모드에서 편집 → 저장
2. 미션 묶음 안 규칙
   - `StartPoint` : 들어왔을 때 위치·방향 (초록 구)
   - `ReturnPadPoint` : 다 고치면 나타날 귀환 발판 위치 (노란 구)
   - `RepairTask` 가 붙은 오브젝트 = 수리 지점. **위에서부터 체크리스트 순서**, `title` 이 체크리스트 이름
   - `MissionSet.arrivalHint` : 처음 들어왔을 때 안내 문구
3. 미션이 끝나면 그 오브젝트의 `RepairTask.Complete()` 호출 → 체크리스트·색 복원·귀환 발판은 자동
4. 임시 미션 바꾸기: `Task_xxx` 의 `PlaceholderRepair` + 빨간 상자를 지우고 실제 미션 배치 (RepairTask 는 남김)
5. 확인: 씬을 열고 Play → F9 (자동 시연) 또는 직접 플레이. **Play 후 씬이 바뀌었다고 해도 저장하지 말 것**

## 기획안 v3 미션 구현 (P_W1_Missions)
- **#1 다리** `Task_Bridge` + `BridgeMission`: 판자 3장(Plank_1~3)을 Slot_1~3 에 끼움 → 각 Nail 을 망치로 3번 → 고정된 판자는 밟을 수 있음 → 밧줄(RopeEnd)을 건너편 기둥(RopeSocket)에 연결 → 다리 완성
- **#2 골목** `VillageStory`: 다리 완성 → 촌장(Chief)이 와서 대사 → 바닥 화살표(PathArrows) 따라 광장 / 우물 뒤 투구 고양이(Cat, 이스터에그)
- **#3 조각상** `Task_Statue` + `StatueMission`: 팔·방패·투구 장식 조각을 Socket_arm/shield/crest 에 (안 맞으면 튕김) → 이음매 3곳 망치 2번씩 → 분수 물 → 촌장이 톱니(Gear) 건넴
- **#4 시계탑** `Task_ClockTower` + `ClockTowerMission`: 톱니를 GearSocket 에 → 태엽 손잡이(RotaryHandle) 돌림 → 시계 움직임·종 3번·주민 3명 광장으로·저녁 → 촌장 인사 → ReturnPortal 열림
- 대사·위치는 각 컴포넌트 Inspector 에서 바로 수정 가능 (VillageStory 의 line*, 위치 마커 ChiefMeet/ChiefPlaza/ChiefTower)

## 쓸 수 있는 공통 부품 (용성 영역 — 고칠 게 있으면 용성에게)
- `RotaryHandle` 손잡이 돌리기 (task 지정 시 자동 완료) · `RepairSocket` + `RepairPart` 부품 끼우기 (acceptId 맞춤)
- `PressButton` 버튼 · `PlaceholderRepair` 임시 · `PathUnlock` 수리 전까지 텔레포트 바닥 잠금 (세계 루트 기준 경로)
- `Hammerable` 망치로 n번 두드리기 (ready 일 때만) · `MarkerGlow` 주황/노랑 수리 표시 (nearDistance: 멀면 노랑·가까우면 주황)
- `SimpleNPC` 걷기(WalkTo)·말하기(Say)·들고 다니기(Carry) · `PortalGate` 포탈 (ExitToShop = 수리점 귀환)
- `GuideMessage.Show("문구", 초, 성공여부)` 안내 · `ShopSfx.Play(ShopSfx.Success)` 효과음 · `XRFeedback.Pulse(손, 세기, 시간)` 진동
- 저폴리 머티리얼 `M_LowPolyModels`(팔레트) 를 쓰면 창문(WARM 색)이 시간대에 맞춰 자동으로 빛남
- 글자: `Miniature.KoreanFont.Get()` (G마켓 산스)

## 중세마을 1 (2026-12-02, Quaternius Medieval Village MegaKit 무료판, CC0)
- 에셋: `Taesin/ThirdParty/MedievalVillageMegaKit/` (FBX 176개, 텍스처 1024 제한, 머티리얼 `Materials/M_MVK_*`)
- 만들기: 메뉴 `Tools/Taesin/중세마을1 만들기 (P_TownA)` (Taesin/Editor/Village1Builder.cs)
  - P_TownA 의 옛 임시 미니어처(Ground, Castle, Bridge, House_A 등)는 **지우지 않고 꺼 둠** (씬이 안쪽을 참조해서)
  - 새 마을은 `P_TownA/Village1 (태신)` 아래. 다시 돌리면 이 아래만 새로 만듦. 3단 지형: 아래층(앞, y=2)·광장(y=5)·위층(뒤, y=8) + 외딴 집 바위·다리
  - 지형 메시: `Taesin/Meshes/Village1/`. 미션 묶음 StartPoint·ReturnPadPoint 도 새 마을 위치로 옮김
- 사진: `Tools/Taesin/중세마을1 미리보기 사진` → `Temp/Village1Shots/*.png` (씬 안 건드림)
- 진입: `Taesin/Scripts/Village1Entry.cs` (Play 때 자동 생성). 작업대 모형의 성문 앞 노란 표시에 손을 대면 들어감. 포탈 없음
  - Play 중에만: 작업대 포탈(BenchPortal) 끄기, 받침판(Diorama_Plinth) 크기를 마을에 맞추기, 실제 크기 마을 바닥에 텔레포트 붙이기
  - 편집 화면에서 BenchPortal 숨기기: `Taesin/Editor/HideBenchPortal.cs` (Scene 뷰 숨김만, 씬은 안 바뀜)
- 테스트: Play 후 `Tools/Taesin/테스트/1 → 2` (작업대까지 진행 → 입구 손 대기)
- 피라미드 테스트(P_PyramidRepairTest)의 testOnPlay 는 끔 (켜 두면 작업대 마을을 가림)

## 모형 A 성당 수리 (2026-12-02, 완성/A_건물)
- Play 하면 작업대에 성당이 놓이고 부품 11개를 순서대로 끼움 (자세한 건 `완성/A_건물/README_A_건물.md`)
- Play 동안 중세마을 1 모형·진입 표시는 꺼짐. 끄려면 `P_A_Cathedral` 의 `AssemblyRepair.testOnPlay` 해제
- 다시 만들기: `Tools/Taesin/모형 A 성당 수리 만들기`. 시험 키 F7

## 주의
- 모형 프리팹은 **작업대 위 작은 모형과 실제 크기 세계가 같은 프리팹**. 모형 프리팹에 클릭되는 것(콜라이더+인터랙터블)을 넣으면 작업대 모형에서도 눌림 → **상호작용은 미션 묶음 프리팹에**, 모형 프리팹은 보이는 것만
- 실제 크기 세계 바닥의 텔레포트(TeleportationArea)는 씬(용성)에서 붙임. 바닥 이름(`Ground`)을 바꾸면 용성에게 알려 주기
- `Tools/Miniature/Build Medieval Town` 을 다시 돌리면 P_TownA 가 새로 만들어짐 → 태신이 P_TownA 를 손으로 고쳤다면 **돌리지 말 것**
- 세계를 새로 추가(④ 등)하려면 용성에게 요청 (씬·흐름 연결 필요)

## 중세마을 1 석상 수리 (2026-12-04)
- 에셋: `Taesin/ThirdParty/KnightStatue/` (Asset Store "Knight Statue", URP 판에서 석상·방패 모델·재질·텍스처만 가져옴, 텍스처 2048 제한)
- 석상은 `P_W1_Missions` → `Task_Statue (조각상)` → `KnightStatue (석상 수리)` (광장 가운데 KnightStatuePoint 자리, 아래쪽 나무 쪽을 봄, 원형 받침판 위)
- 투구(목까지 머리 통째로)·사진 기준 오른쪽 팔·방패가 석상 앞 땅에 떨어져 있음 → 들고 가서 대면 끼워짐 (순서 상관없음). 튜토리얼 아님: 자리는 미리 안 보이고, 들고 가까이(revealDistance 1.2m) 가면 흰색, 끼울 만큼 가까우면 하늘색
- 떼어 낸 목·팔 끝은 막아 둠. 안 끼운 부품이 석상 몸 안에 끼이거나 떨어지면 1.5초, 30초 방치하면 처음 자리로
- 3개 다 끼우면 `RepairTask.Complete()` → 체크리스트 "석상" 완료
- 스크립트: `Scripts/StatueRepair.cs`, `StatuePiece.cs` / 시험 키 F8 = 부품 하나 자동으로 끼우기
- 다시 만들기: `Tools/Taesin/중세마을1 석상 수리 만들기` (`Editor/KnightStatueBuilder.cs`). 자르는 위치·크기·방향·부품 놓인 자리는 그 파일 맨 위 값 (HeadCutY, ArmSide, S, Yaw …)
  - 다시 돌리면 `KnightStatue (석상 수리)` 만 새로 만듦 (손으로 고친 건 덮어씀)
- 사진: `Tools/Taesin/중세마을1 석상 미리보기 사진` → `Temp/KnightStatueShots/statue.png`
- Play 시험: `Tools/Taesin/테스트/5`(F9) → `2`(진입) → `10a 석상 앞에 서기` → `10b`(3번) → `10c 상태`

## 중세마을 1 돌다리 수리 — 거인 수리 (2026-12-04)
- 돌다리(성 쪽 섬 ↔ 집 섬)를 `P_TownA` → `Village1 (태신)/Walkable (텔레포트 바닥)/Bridge_Split (다리 3조각)` 아래 5조각으로 나눔:
  `BridgeEnd_L`, `BridgePiece_1 (왼쪽)`, `BridgePiece_3 (가운데)`, `BridgePiece_2 (오른쪽)`, `BridgeEnd_R`. 돌블록은 블록 단위로 나눠서 경계가 돌 무늬를 따라감. 다리 위 흙길·짙은 돌 테두리도 조각에 같이 들어감
  - 원래 `BP_bridge`·`BridgeBlocks`·`BP_stoneDark` 는 꺼 둠, `BP_dirt` 는 다리 부분만 뺀 메시(`BP_dirt_noBridge`)로 바뀜. 메시: `Taesin/Meshes/Village1BP/BridgeSplit/`
- 미션: `P_W1_Missions` → `Task_Bridge (다리)` → `StoneBridge (다리 수리)` (`StoneBridgeRepair` + 조각 3개 `StoneBridgePiece`). 옛 판자 미션(BridgeMission)은 꺼진 채 그대로
  - Play 하면 가운데 3조각이 작업대 모형·실제 크기 마을 둘 다에서 사라지고, 같은 모양 조각 3개가 작업대 앞쪽 모서리(모형 다리 가까운 쪽)에 놓임 (모형이 작업대에 올라온 뒤에만 보임)
  - 튜토리얼 아님: 빈자리는 미리 안 보임. 조각을 들고 가까이(revealDistance) 가면 그 자리가 흰색, 끼울 만큼 가까우면 하늘색. 가운데 조각은 양쪽을 먼저 끼워야 함
  - 작업대 밖으로 떨어지면 1.5초, 30초 방치하면 처음 자리로
  - 다 끼우기 전에는 실제 크기 마을의 끊긴 구간 양쪽 끝에 보이지 않는 벽 → 소인 못 건넘. 다 끼우면 벽 사라지고 `RepairTask.Complete()` → 체크리스트 "다리"
  - 석상과 순서 상관없음. 작업대 위 자리는 `StoneBridgeRepair.benchSpots` (작업대 기준 좌표)
- 시험 키 F4 = 다음 조각 자동으로 끼우기
- 다시 만들기: `Tools/Taesin/중세마을1 다리 수리 만들기` (`Editor/StoneBridgeBuilder.cs`, 조각 경계 = 맨 위 `Cuts`). 다시 돌리면 `Bridge_Split` 와 `StoneBridge (다리 수리)` 만 새로 만듦
- Play 시험: `5`(F9) → `11d 상태` → `11b`(3번) / 소인 막기: `2`(진입) → `11a 다리 왼쪽 끝에 서기` → `6`(3m 걷기, 0.6m 에서 막힘)

## 중세마을 1 계단 (2026-12-04)
- Stairs_A (1층 2.52 ↔ 2층 4.92) = 곡선 계단 12단 90°. 서쪽 길에서 들어가 왼쪽으로 돌며 북쪽 광장으로 올라감, 바깥 곡면이 길 쪽. 메시 `Taesin/Meshes/Village1BP/Stairs_A_Curved2.asset`
- Stairs_C (1.5층) 는 원래 BP_steps_C.obj 로 되돌림. `Stairs_A_Curved.asset`, `Stairs_C_Curved.asset` 은 안 쓰는 파일 (지워도 됨)
- 씬의 Stairs_A/B Mesh 손수정 값을 P_TownA 프리팹에도 넣어 작업대 모형과 맞춤
- 테스트: Play → 5(F9) → 2(진입) → `Tools/Taesin/테스트/9d. 곡선 계단 A 걸어 오르기`
- (12-04 수정) 계단 A 를 좌우로 뒤집음 → 올라가며 오른쪽으로 돎. 지금 쓰는 메시는 `Stairs_A_Curved3.asset` (Curved, Curved2 는 안 씀). 위치·각도는 태신이 씬에서 옮긴 값(Mesh lp 9.54,0,-4.63 / 회전 y 54.27)을 프리팹에도 넣음 — 씬은 태신이 직접 저장

## 중세마을 1 집 벽 수리 + 못 박기 (2026-12-04)
- 대상: 다리 건너 집 `House_21` 정면(문 있는 쪽) 1층 벽 3장 (들보 아래~땅, 모서리 기둥·문은 그대로). P_TownA 는 안 바꿈 — Play 때 숨김
- 미션: `P_W1_Missions` → `Task_ClockTower` (체크리스트 "집 벽") → `HouseWall (집 벽 수리)` (`HouseWallRepair` + 작업대 벽 `HouseWallPiece`)
  1. 벽(거인): 벽이 모형·실제 크기 마을 둘 다에서 빠지고 뚫린 자리는 검은 막(집 콜라이더는 그대로라 소인 못 들어감). 작업대 앞쪽에 벽이 누워 있음 → 들어서 모형 집에 대면 끼움 (흰색/하늘색, 미리 표시 없음). 다리 수리 전에도 가능
  2. 못(소인만): 벽을 끼운 뒤 작은 몸으로 집 앞에서 잡는 키 → 손에 망치. 못 자리 가까이(손 1.3m) 또는 못 자리를 보면서(3m, 30°) 잡는 키를 꾹 → 못이 생기고 망치 3번 → 1개. 네 모서리 4개 → `RepairTask.Complete()`
  - 못 자리 표시: `glowMarkers` 켬 = 노랗게 빛남, 끔 = 표시 없음. **Play 중 F2 로 바꿔 비교**
  - 못 위치 `nailPoints` (집 기준 좌표), 망치 3번 = `hitsPerNail`
- 모두 끝나면: `AutoReturn (모두 끝나면 30초 뒤 귀환)` (`Village1AutoReturn`) → 30초 뒤 가게로 자동 귀환 (그 전에 귀환 발판·왼손 X 로 나가도 됨), 이후 재입장 불가
- 시험 키 F3 = 벽 끼우기 → 그다음부터 못 하나씩. 메뉴 `테스트/12a~12d`
- 다시 만들기: `Tools/Taesin/중세마을1 집 벽 수리 만들기` (`Editor/HouseWallBuilder.cs`)
- 다리: 끼운 조각은 작업대 위에 다시 안 나타나게 매 프레임 확인 (12-04)

## 모형 B 비행선 (2026-12-04, 완성/B_작은물건)

- 내부 수리 3개 (순서 무관, `AirshipInteriorRepair` / `AirshipPiece`): 수리_1 레버(통로 쪽 레버, 바닥 → 패널 홈), 수리_2 조타 핸들(객실 탁자 → 기둥), 수리_3 톱니(엔진 왼쪽 위 큰 톱니 Gear_A, 바닥 → 엔진). 흰 자리 미리 표시, 들고 가까이 = 하늘색, 엉뚱한 자리에 대면 맞는 부품 노랑, 떨어짐·끼임 1.5초 / 방치 30초 원위치
- 톱니를 끼우면 톱니 3개·엔진 바퀴·작업대 모형 프로펠러가 돎 (`AirshipSpinner`, 3D뷰어와 같은 속도). 셋 다 끼우면 완료 → 30초 귀환, 가게에서 프로펠러 4초 보여 준 뒤 중세마을 1. F10 = 하나씩 자동 끼우기
- 씬 상시 배치: `Tools/Taesin/미니어처 씬에 배치` → `--미니어처 (태신)--/B 비행선/외부`(4,0,80), `내부`(260,0,260) 에 프리팹 인스턴스. Play 중엔 차례 전까지 숨었다가 작업대로 옮겨짐. 씬 저장은 직접 Ctrl+S
- 원본: 태신이 준 `모형B_비행선_최종.zip` — GLB 는 `완성/B_작은물건/GLB/`, blend·3D뷰어 html 은 `Source~/` (Unity 가 안 읽는 폴더)
- 다시 만들기: `Tools/Taesin/모형 B 비행선 만들기` (`완성/B_작은물건/Editor/AirshipBuilder.cs`). glTF 패키지 없이 GLB 를 직접 읽어 메시(`Meshes/`)·색 머티리얼(`Materials/M_B_*`)·프리팹을 만듦. 모델은 GLB 그대로
  - `Resources/B_Airship/P_B_Airship.prefab` = 작업대 위 비행선 모형 (+ `AirshipRepair`), 작업대 기준 자리·방향은 빌더 맨 위 `BenchLocal`, `BenchYaw`
  - `Resources/B_Airship/P_B_Interior.prefab` = 비행선 내부 (실제 크기 6×12m, MeshCollider, 점광원 3개, `StartPoint (B 내부 시작)`). Play 때 (260,0,260) 에 놓임
- 순서: A 성당 다 고침 → 성당 치우고 작업대에 비행선 → 곤돌라 옆 노란 표시에 손/레이 → 내부로 바로 들어감 → 수리 완료(`AirshipRepair.Complete()`) → 30초 뒤 자동 귀환(그 전에 왼손 X 나가기 창 가능), 완료 뒤 재입장 불가 → 가게로 돌아오면 비행선 치우고 작업대에 중세마을 1
- 가게 흐름(ShopFlow, 용성)은 안 건드리려고 MiniatureTravel 의 페이드·이동 공개 함수만 씀 (B 안에 있어도 `MiniatureTravel.InMiniature` 는 false, 대신 `AirshipRepair.Inside`)
- 수리 미션 내용은 아직 없음 (튜토리얼: 흰 자리 미리 표시·잘못 주우면 노랑 — 미션 정해지면 넣기). 시험 키 F10 = B 수리 완료
- F9 = 한 단계씩: 성당 → (작업대에 B) → 다시 F9 = B 완료·나옴 → 작업대에 중세마을 1 + 흐름 작업대 단계. 끄려면 `P_B_Airship` 의 `useInOrder` 해제(성당 다음 바로 중세마을 1)

## Play 중 Hierarchy 정리 (2026-12-04)
- `Scripts/MiniatureHierarchy.cs`: Play 하면 `--미니어처 (태신)--` 아래 A 성당 / B 비행선(외부, 내부/수리_1·수리_2) / 중세_1 / 중세_2 (아직 없음) / 공통 (태신 시스템) 에 태신 오브젝트를 모음. 씬은 안 바뀜
- 중세마을 1 모형(P_TownA 인스턴스)·미션 묶음은 용성 그룹(--TOWN A--, 작업대 DioramaCarrier) 안에 그대로 (흐름이 그 자리를 씀)

## 중세마을 1 키트집 마을로 교체 (2026-12-08)
- 태신이 준 `중세_1_키트집_Unity.zip` → `Town/Medieval_1_Kit/` (FBX + Textures, 원본 blend·glb·뷰어 html 은 `Source~/`)
- 메뉴 `Tools/Taesin/중세마을1 키트집 마을로 바꾸기` (`Editor/Village1KitBuilder.cs`): P_TownA/Village1 의 집·지형을 키트 마을로 바꿈
  - 옛 마을은 처음 한 번 `Archive/P_Village1_v2_1204 (보관).prefab` 로 보관. 옛 `Buildings`·`Land`·`Nature` 는 이름 뒤 "(12-04 옛, 꺼 둠)" 으로 꺼 둠, 옛 흙·풀·계단 바닥도 꺼 둠
  - 새 것: `Buildings (건물)` (키트 집 15채, 집마다 BoxCollider), `Land (절벽·바위)` (MeshCollider), `Nature (나무·울타리)`, `Walkable/KitGround (키트 마을 바닥)` (MeshCollider → 텔레포트·계단 걷기)
  - 다리는 옛 돌다리(Bridge_Split) 그대로, 키트 마을의 새 돌다리·난간은 안 넣음. 석상·보이지 않는 벽·진입/귀환 자리 그대로
  - 키트 `집_14` (다리 건너 집) 은 이름 `House_21` 로, 정면이 -Z 를 보게 감쌈 (집 벽 수리가 이 이름을 씀)
  - 다시 돌리면 새로 넣은 것만 지우고 다시 만듦. 키트 높이 맞춤 YOffset 2.2, Y 180° (FBX 가 좌우 뒤집혀 들어옴)
- 집 벽 수리: 떼어 내는 조각 = 정면 1층 창문 벽 2장 + 문 벽 + 창문 2개 + 덧문 2개 (문짝은 집에 남음). `HouseWallRepair.WallPivot/HoleSize/IsWallPart`. 못 4개 자리는 새 벽 네 모서리. 빌더 `중세마을1 집 벽 수리 만들기` 다시 돌림
- 이 합본 프로젝트에서 P_TownA 위치가 `Taesin/Town/P_TownA.prefab` 으로 바뀌어서 Taesin/Editor 빌더들의 경로도 고침
- 땅 텍스처 (12-08): 메뉴 `Tools/Taesin/중세마을1 땅 텍스처 (흙·잔디)` (`Editor/Village1GroundTextures.cs`). 코드로 만든 256px 흙·잔디 텍스처(`Materials/Village1Kit/`), 바닥 메시는 마을 좌표 UV 복사본(`Town/Meshes/KitGround/`). 4m 마다 반복. 얼룩 세기·점 개수는 파일 안 값. 키트 마을을 다시 바꾸면 이것도 다시 돌릴 것
- 광택 없앰 (12-08): 키트 FBX 머티리얼 26개를 `Town/Medieval_1_Kit/Materials/` 로 꺼냄(FBX 가 이걸 씀). 유리 빼고 Smoothness 0.05·반사광·환경반사 끔 (유리 0.3). 광택은 이 .mat 들에서 바로 고치면 됨
  - 주의: FBX 머티리얼을 꺼내면 프리팹의 옛 참조가 끊겨서 P_TownA·P_W1_Missions 안 참조를 새 .mat 로 바꿔 둠. FBX 머티리얼 설정(Remap)은 건드리지 말 것
- 키트 텍스처 설정 (12-08): `Town/Medieval_1_Kit/Textures/*_Normal*` 은 Texture Type = Normal map 이어야 함 (Default 면 벽이 검게 얼룩짐). ORM·Roughness 는 sRGB 끔

## 12-08 키트집 마을 손보기 (집 콜라이더·계단·다리)
- 메뉴 `Tools/Taesin/중세마을1 집 콜라이더·계단 경사 맞추기` (`Editor/Village1KitFixes.cs`)
  - 집 BoxCollider 를 지붕·처마 빼고 벽에 딱 맞게(여유 5cm) → 집 사이 길로 다닐 수 있음
  - 계단 3곳(키트 마을_Mesh_37~44, 45~48, 49~52)에 안 보이는 경사판 `StairRamps (계단 경사판, 안 보임)` → 빠르게 이동해도 올라감. 경사판은 칸마다 앞 모서리를 잇는 선 (모서리가 0.16m 넘게 튀어나오면 CharacterController stepOffset 0.16 에 걸림)
- 돌다리: 손으로 놓을 때 자리에서 10cm(`placeDistance`) 안이면 끼워지고 작업대 조각은 사라짐 (전에는 5cm 라 살짝 빗나가면 조각이 그대로 남았음)
- 집 벽이 얼룩덜룩하던 것: 노멀맵이 일반 텍스처로 들어와 있던 문제 → 노멀맵 설정으로 바꿈 (문도 같이 정상)
