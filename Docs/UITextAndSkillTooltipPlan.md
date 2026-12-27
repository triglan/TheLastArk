# TheLastArk 인게임 UI 문장 포멀화 및 스킬 툴팁 개선 작업 계획서

작성일: 2026-11-30  
대상 프로젝트: `TheLastArk` (Unity 2022.3.62f3 LTS)

---

## 1. 작업 배경 및 목표

현재 프로젝트에는 인게임 언어·문체·용어 규칙 문서가 별도로 없으며, 여러 시점에 작성된 UI 스크립트와 데이터 에셋에 다음과 같은 문제가 혼재되어 있습니다.

1. **문체 혼용**: 합쇼체(`~합니다`), 해요체(`~해보세요`, `~네요`), 음슴체(`~됨`, `~함`, `~뽑음!`), 해라체(`~한다`, `~았다`)가 화면마다 섞여 있음.
2. **구어체·은어·약어 노출**: `"풀피 달성!"`, `"0코"`, `"3코 이상"`, `"공/주"`, `"체/정"`, `"마저"`, `"당첨!"`, `"리롤"`(vs `"새로고침"`) 등.
3. **개발자/임시 문구 노출**: `"(기차 커스텀 그래픽 바인딩 준비 완료)"`, `"장비 시스템 활성화됨 (장비 보유 내역 없음)"`, 영어 enum(`SingleEnemy`, `Damage`) 직접 출력 등.
4. **과도한 느낌표·이모지**: 일반 상태 알림에도 `!`가 남발되며 `✨`, `💥`, `🚆`, `🔄` 이모지가 혼재.
5. **용어·맞춤법 불일치**: `Gold`/`G`/`골드`, `HP`/`체력`/`내구도`, `AP`/`행동력`/`코스트`, `패널티`/`페널티`, `갯수`(→`개수`), `스킬으로`(→`스킬로`), `할 때 마다`(→`할 때마다`).
6. **스킬 툴팁 가시성 부족 및 장황함**: 최근 풀(Pull)로 개편된 `SkillTooltipUI` / `SkillDescription` / `HoverTooltipPanel`이 단색 평문으로 출력되고, 상단 조건이 세로로 길게 쌓이며, 비전투 시 수식이 문장 중간을 끊고 장문 서술이 많음.

**목표**:
- 공식 인게임 문체·용어 규칙 문서를 수립한다.
- 스킬 툴팁의 가독성(키워드/수치 강조, 조건 압축, 문장 간결화)을 개선한다.
- 전체 UI 스크립트 및 데이터 에셋의 문장을 일관된 포멀 톤으로 정리한다.

---

## 2. 착수 전 결정 필요 항목

새 PC에서 작업을 시작할 때 아래 3가지를 먼저 확정하고 진행합니다.

- [ ] **안내·명령형 어미**: `"~하십시오."`(격식 높음) vs `"~하세요."`(정중하고 부드러움)
- [ ] **캐릭터성이 담긴 대사/스킬명 처리**:
  - `세레스` 스킬명(`"가자 댕댕아!"`, `"저쪽을 공격해!"`) 유지 여부
  - `Evt_SuspiciousMerchant.asset` 상인 대사(`"안냥!!"`, `"보고 가랑!"`) 유지 및 서술문만 정리할지 여부
- [ ] **디버그 UI 문구 유지 여부**: `SettingsPopupUI`, `MapScene`, `BattleDebugVictoryButton`, `BattleDebugPanel` 등의 개발용 치트/디버그 문구는 그대로 둘지 여부

---

## 3. 인게임 언어·문체·표기 통일 기준 (초안)

작업 착수 시 `Docs/UITextStyleGuide.md`로 정식화하고 `AGENTS.md`에서 참조하도록 연결합니다.

| 항목 | 통일 기준 | 변경 전 → 변경 후 예시 |
| :--- | :--- | :--- |
| **시스템 안내 · 알림** | 격식 있는 합쇼체(`~합니다.` / 확정된 안내 어미), 불필요한 `!` 제거 | `"골드가 부족합니다!"` → `"골드가 부족합니다."`<br>`"출발할 승무원을 먼저 선택해주세요!"` → `"출발할 승무원을 먼저 선택하십시오."` |
| **설명 · 툴팁 본문** | 합쇼체(`~합니다.`) 통일 (짧은 스탯·요약 라벨은 명사형 종결) | `"비용이 0이 됨"` → `"비용이 0이 됩니다."`<br>`"첫 피해를 무시함"` → `"첫 피해를 무시합니다."` |
| **은어 · 약어 · 구어체** | 공식 게임 용어로 치환 | `"풀피 달성!"` → `"체력 최대 도달"`<br>`"0코"` / `"3코 이상"` → `"비용 0"` / `"비용 3 이상"`<br>`"공/주"`, `"체/정"`, `"마저"` → `"공격력·주문력"`, `"체력·정신력"`, `"마법 저항"`<br>`"당첨!"` → `"획득"`, `"리롤"` → `"새로고침"` |
| **임시 · 개발자 문구** | 사용자용 정식 문구로 교체, 영어 enum 한글화 | `"(기차 커스텀 그래픽 바인딩 준비 완료)"` → 제거<br>`"장비 시스템 활성화됨 (장비 보유 내역 없음)"` → `"보유 중인 장비가 없습니다."`<br>`"SingleEnemy / Damage"` → `"적 1명 / 피해"` |
| **이모지 · 장식 기호** | UI 본문 내 이모지(`✨`, `💥`, `🚆`, `🔄`) 제거 | `"💥 버스트 초과!"` → `"버스트 초과"` |
| **용어 · 맞춤법** | 단위/외래어/맞춤법 통일 | `Gold`/`G` → `골드` (버튼 내 축약은 `G`로 통일)<br>`패널티`/`페널티` → `페널티`<br>`갯수` → `개수`, `스킬으로` → `스킬로`, `할 때 마다` → `할 때마다` |

---

## 4. 스킬 툴팁 가시성 및 문장 압축 설계

### 관련 파일
- `Assets/Scripts/UI/SkillTooltipUI.cs`
- `Assets/Scripts/UI/SkillDescription.cs`
- `Assets/Scripts/UI/HoverTooltipPanel.cs`
- `Assets/Resources/Characters/Player/Data/*.asset` (8종: `Arbalist`, `Archmage`, `Assassin`, `Bulwark`, `Doomsayer`, `Guardian`, `Pathfinder`, `Temp`)

### 핵심 개선 항목
1. **상단 조건 영역 1줄 압축 (`SkillTooltipUI.cs`)**
   - 현재: `제한`, `주사위`, `충전`, `재사용`, `원초 마력`, `상태`가 각각 줄바꿈되어 본문 전 3~5줄 차지.
   - 개선: 조건 항목들을 중점(`·`)으로 연결해 1줄 요약으로 압축 (`제한: 짝수 · 주사위 2개 · 원초 마력 30+`), 사용 불가 `상태`만 별도 경고 줄로 표시.
2. **수치·피해 유형·상태이상·분기 키워드 하이라이트 (`SkillDescription.cs`)**
   - 동적 수치(`{amount}`, `{value}`, `{chance}`, `{pages}`)를 **볼드 + 유형별 색상**으로 강조 (물리/마법/정신/보호막/회복).
   - 상태이상·전용 자원 키워드(`출혈`, `기절`, `도발`, `보호막`, `파쇄`, `침식`, `원초 마력`, `축전`, `공포`, `집중`, `관통`, `사냥 표식`) 및 분기 라벨(`첫 사용:`, `재사용:`, `첫 시전:`, `재시전:`, `1장`~`최종장`)에 색상·볼드 적용.
3. **비전투 수식 가독성 및 문장 압축**
   - 불필요한 `\n\n` 빈 줄과 반복 서술어를 줄여 핵심 효과 위주로 간결화.
   - `누멘` **예언서** 패시브(1장~최종장)의 장별 효과를 짧은 1줄 요약 형태로 정리하고 공백 불균일 교정.
   - 비전투 수식(`SkillDescription.Formula()`)이 문장을 길게 끊지 않도록 간결한 표기(또는 색상/크기 구분) 적용.
4. **스킬 에셋 내 즉시 교정 대상 오타·문체 오류**
   - `Archmage_Data.asset` (**마력탄**): `"피해를 준다."` → 합쇼체(`"피해를 줍니다."`)로 통일
   - `Archmage_Data.asset` (**근원(根源)**): `"원초 마력을 모두 소모해. 적 1명에게..."` → 마침표 오타 수정
   - `Assassin_Data.asset` (**흑사**): `"사용할 때 마다"` → `"사용할 때마다"`
   - `Doomsayer_Data.asset` (**예언서**): 장 번호 뒤 공백 불균일(`"3장  "`, `"4장  "`) 통일

---

## 5. 단계별 작업 목차 (Phase 1 ~ 7)

### Phase 1. 언어 규칙 문서 수립
- `Docs/UITextStyleGuide.md` 작성
- `AGENTS.md`에 UI 문구 작성 시 `Docs/UITextStyleGuide.md` 준수 규칙 추가

### Phase 2. 스킬 툴팁 가시성 & 8종 캐릭터 스킬 설명 개선
- `Assets/Scripts/UI/SkillTooltipUI.cs`
- `Assets/Scripts/UI/SkillDescription.cs`
- `Assets/Scripts/UI/HoverTooltipPanel.cs`
- `Assets/Resources/Characters/Player/Data/*.asset` (8종 전체)

### Phase 3. 메인 메뉴 · 방주 성장 · 출발 준비
- `Assets/Scripts/UI/MainMenuUI.cs`
- `Assets/Scripts/UI/MainMenuCharacterPresentation.cs`
- `Assets/Scripts/UI/MainMenuArk.cs`
- `Assets/Scripts/UI/ArkScreen.cs`
- `Assets/Scripts/UI/ArkNodeView.cs`
- `Assets/Scenes/MainMenu.unity` (직렬화 텍스트 동기화 확인)

### Phase 4. 전투 HUD · 패닉 · 알림 · 결과
- `Assets/Scripts/Battle/BattleManager.cs`
- `Assets/Scripts/Battle/BattleManager.Panic.cs`
- `Assets/Scripts/Battle/PanicState.cs`
- `Assets/Scripts/Skills/EffectEngine.cs`
- `Assets/Scripts/Character/BattleCharacter.cs`
- `Assets/Scripts/UI/BattleResultUIManager.cs`
- `Assets/Scripts/UI/BattleMapPopupUI.cs`
- `Assets/Scripts/UI/BattleHoverTooltip.cs`

### Phase 5. 넥서스 모듈 UI & 데이터
- `Assets/Scripts/Data/NexusModuleData.cs`
- `Assets/Scripts/UI/GambleDiceUI.cs`
- `Assets/Scripts/UI/LimitCardUI.cs` / `Assets/Scripts/Battle/LimitCardManager.cs`
- `Assets/Scripts/UI/ClusterCardUI.cs` / `Assets/Scripts/Battle/ClusterCardManager.cs`
- `Assets/Scripts/UI/ArcanaCardUI.cs` / `Assets/Scripts/Battle/ArcanaCardManager.cs`
- `Assets/Scripts/UI/SinModuleUI.cs` / `Assets/Scripts/Battle/SinModuleManager.cs`

### Phase 6. 마을 · 기차 관리 · 통합 관리 · 환경설정
- `Assets/Scripts/Village/VillageManager.cs`
- `Assets/Scripts/UI/ShopUI.cs`
- `Assets/Scripts/UI/ForgeUI.cs` / `Assets/Scripts/UI/ForgeUI.Synthesis.cs`
- `Assets/Scripts/UI/TavernUI.cs`
- `Assets/Scripts/UI/MaintenanceUI.cs`
- `Assets/Scripts/UI/TrainManagementUI.cs` / `Assets/Scripts/UI/TrainManagementUI.Presentation.cs`
- `Assets/Scripts/UI/ManagementUIManager.cs` / `Assets/Scripts/UI/ManagementUIManager.Presentation.cs`
- `Assets/Scripts/UI/EquipmentComparison.cs`
- `Assets/Scripts/Run/TrainManager.cs` / `Assets/Scripts/Data/TrainPartData.cs`
- `Assets/Scripts/UI/SettingsPopupUI.cs`

### Phase 7. 데이터 에셋 & 이벤트
- `Assets/Scripts/Character/SynergyDatabase.cs` (`갯수` → `개수` 등)
- `Assets/Scripts/Data/EquipmentDatabase.cs` (`마법장 갑주` 음슴체 등)
- `Assets/Resources/Relics/*.asset` (`스킬으로` → `스킬로`, `할 때 마다` → `할 때마다`, 문체 통일)
- `Assets/Resources/Consumables/*.asset`
- `Assets/Resources/Characters/Enemy/Data/*.asset` (적 역할 설명 해라체 통일 여부 검토)
- `Assets/Scripts/Map/Events/EventManager.cs` / `Assets/Scripts/Map/Events/EventPopupUI.cs`
- `Assets/Resources/Events/Common/*.asset` (서술문 비격식 표현 정리)

---

## 6. 검증 체크리스트

- [ ] Unity 컴파일 오류 없음 확인
- [ ] 기존 Edit Mode 테스트(`BattleHoverTooltipTests`, `CharacterSkillTests`, `ArbalistSkillTests`, `ArchmageSkillTests`, `BulwarkSkillTests`, `DoomsayerSkillTests` 등) 통과 확인
- [ ] Play Mode에서 메인 메뉴 → 전투 툴팁(전투 중/비전투) → 마을 → 기차/통합 관리 창 텍스트 줄바꿈·오버플로우·TMP 리치태그 정상 렌더링 확인
- [ ] `.asset` 수정 후 Unity 직렬화 참조 손상 없음 확인
