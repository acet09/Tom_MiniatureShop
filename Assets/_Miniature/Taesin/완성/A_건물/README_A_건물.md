# 모형 A (건물) — 고딕 성당 수리

Play 를 누르면 작업대 위에 성당이 놓이고, 흩어진 부품 11개를 순서대로 다시 끼운다.
(중세마을 1 모형과 진입 표시는 Play 동안만 꺼짐. 씬은 바뀌지 않음)

## 순서 (체크리스트 "성당 (n/11)")
1~4. 왼쪽 정면 탑 통째로 층 쌓기: 아래층 → 위층 → 첨탑 지붕 → 금 십자가
5~7. 오른쪽 옆면 버팀기둥 1·3·4번 (앞에서부터 1번. 모양이 같아서 아무 기둥이나 끼워도 됨)
8. 1번 기둥 옆 창문
9~11. 정면 장미창: 파랑(꽉 찬 원판) → 빨강 → 노랑

## 튜토리얼 표시 (피라미드 방식)
- 다음 자리: 흰색 반투명 (항상) / 맞는 부품을 가까이 들면 하늘색
- 틀린 부품을 자리로 가져가면 지금 끼울 부품이 금색으로 빛남
- 시작 안내 "흰색 자리에 맞게 설치하세요" 4초 뒤 사라짐
- 시험용: F7 = 다음 부품 자동으로 끼우기

## 잃어버린 부품 되돌리기 (아직 안 끼운 부품만)
- 건물 안쪽(본체 범위)에 끼였거나 작업대 아래로 떨어지면 1.5초 뒤 처음 자리로
- 안전장치: 처음 자리를 벗어난 채 30초 동안 아무도 안 잡으면 처음 자리로
- 시간은 `AssemblyRepair` 의 returnDelay / lostSeconds 에서 조절 (lostSeconds 0 = 끔)
- 성당 높이 약 0.7m (진열장 성당의 1.4배, 가로·세로·높이 같은 비율). 바꾸려면 `CathedralBuilder.S` 고치고 메뉴 다시 실행

## 편집 화면
- `Taesin/Editor/HideBenchPortal.cs` 가 편집 화면(Scene·Game 뷰)에서 작업대 포탈과 중세마을 1 모형을 안 보이게 함
  (저장되지 않는 표시 설정이라 씬은 안 바뀜. 성당 testOnPlay 를 끄면 마을 모형은 다시 보임)

## 파일
| 무엇 | 위치 |
|---|---|
| 프리팹 (Play 때 자동으로 작업대에) | `Resources/A_Cathedral/P_A_Cathedral.prefab` |
| 수리 스크립트 | `Scripts/AssemblyRepair.cs`, `AssemblyPiece.cs`, `CathedralRepairBoot.cs` |
| 다시 만들기 메뉴 | `Tools/Taesin/모형 A 성당 수리 만들기` (`Editor/CathedralBuilder.cs`) |
| 메시·머티리얼·텍스처 | `Meshes/A_Cathedral.asset`, `Materials/`, `Textures/` |

- 끄려면: 프리팹의 `AssemblyRepair → testOnPlay` 체크 해제 (그러면 중세마을 1 이 다시 보임)
- 문구·순서 안내는 `AssemblyRepair → steps` 의 goal 에서 바로 수정 가능
- 성당 모양은 용성의 진열장 성당(Model_Cathedral_Gothic)과 같은 치수로 이 폴더에서 다시 만든 것 (용성 파일은 안 건드림)
- 함께 필요한 것: `Taesin/Scripts/Village1Entry.cs` (진입 표시 숨김용), 공통 부품 GuideMessage·GoalHud·ShopSfx·XRFeedback (용성)
