# Raft More Foods

**한국어** | [English](README.en.md)

Raft(Steam)에 요리와 재료를 더하는 모드입니다. Raft Mod Loader(RML)로 실행합니다.

> 상태: **0.1.x (1단계)**. 게임에서 매운탕 조리, 가방 아이콘, 레시피 40개 등록을 확인했습니다. 2단계(손에 든 모습)를 작업 중입니다.

## 추가되는 것

- **요리 40종**: 냄비 요리 33종, 주서기 음료 7종입니다. 매운탕, 미역국, 김치찌개, 참치김밥, 해물파전 같은 한식이 중심입니다.
- **새 재료 10종**
  - 낚시: 오징어, 새우, 문어, 참치(참치는 금속 낚싯대 전용)
  - 나무통·소포: 쌀, 밀가루
  - 제작: 김(바다덩굴 3개)
  - 밭: 마늘, 양파, 배추
- **새 씨앗 3종**: 마늘, 양파, 배추. 나무통에서 나옵니다.
- **레시피 종이 40장**
  - 낚시, 떠다니는 나무통, 장식 소포에서 아직 찾지 못한 것만 나옵니다.
  - 조리대 게시판에 붙이면 게임이 재료 아이콘과 이름을 직접 그려 줍니다.

자세한 수치와 재료는 [`spec.json`](spec.json)에 있습니다.

## 요리 목록

냄비나 주서기에 재료를 넣으면 만들어져요. "A 또는 B"는 둘 중 아무거나 섞어서 넣어도 돼요.

### 냄비 요리 (33종)

| 그림 | 요리 | 재료 1 | 재료 2 | 재료 3 | 재료 4 | 효과 |
|:-:|---|---|---|---|---|---|
| <img src="assets/icons/maeuntang.png" width="48"> | **매운탕** | 고등어 또는 틸라피아 ×2 | 고추 ×1 | 감자 또는 비트 ×1 |  | 달리기 빨라짐 |
| <img src="assets/icons/curry.png" width="48"> | **카레라이스** | 고기 또는 닭다리 ×1 | 강황 ×1 | 감자 ×1 | <img src="assets/icons/rice.png" width="20"> 쌀 ×1 |  |
| <img src="assets/icons/fishcurry.png" width="48"> | **코코넛 생선 카레** | 청어 또는 병어 ×2 | 코코넛 ×1 | 강황 ×1 |  |  |
| <img src="assets/icons/miyeokguk.png" width="48"> | **미역국** | 은빛 해조류 ×2 | 고기 ×1 | 감자 ×1 |  | 하트 추가 |
| <img src="assets/icons/baeksuk.png" width="48"> | **닭백숙** | 닭다리 ×2 | 주니퍼 ×1 | 감자 ×1 |  |  |
| <img src="assets/icons/dakbokkeum.png" width="48"> | **닭볶음탕** | 닭다리 ×2 | 고추 ×1 | 감자 ×1 |  |  |
| <img src="assets/icons/honeychicken.png" width="48"> | **허니 치킨** | 닭다리 ×2 | 꿀 ×1 | 고추 ×1 |  |  |
| <img src="assets/icons/salmonsteak.png" width="48"> | **연어 스테이크** | 연어 ×1 | 강황 ×1 | 감자 ×1 | 빨간 베리 ×1 | 숨 오래 참기 |
| <img src="assets/icons/salmonbutter.png" width="48"> | **연어 버터구이** | 연어 ×1 | 우유 ×1 | 감자 ×1 |  | 숨 오래 참기 |
| <img src="assets/icons/catfishjorim.png" width="48"> | **메기 조림** | 메기 ×1 | 고추 ×1 | 비트 ×1 |  |  |
| <img src="assets/icons/mackerelset.png" width="48"> | **고등어 구이 정식** | 고등어 ×2 | 감자 ×1 | 은빛 해조류 ×1 |  |  |
| <img src="assets/icons/tilapiajjim.png" width="48"> | **틸라피아 버섯찜** | 틸라피아 ×2 | 동굴 버섯 ×1 | 주니퍼 ×1 |  |  |
| <img src="assets/icons/sharkjeongol.png" width="48"> | **상어 전골** | 상어고기 ×1 | 동굴 버섯 ×1 | 우유 ×1 | 감자 ×1 |  |
| <img src="assets/icons/sharkfin.png" width="48"> | **상어 지느러미 수프** | 상어고기 ×1 | 은빛 해조류 ×1 | 동굴 버섯 ×1 | 달걀 ×1 | 하트 추가 |
| <img src="assets/icons/bokjiri.png" width="48"> | **복어 지리** | 독복어 머리 ×1 | 은빛 해조류 ×1 | 주니퍼 ×1 | 감자 ×1 |  |
| <img src="assets/icons/jangjorim.png" width="48"> | **장조림** | 고기 ×1 | 비트 ×2 | 꿀 ×1 |  |  |
| <img src="assets/icons/skewer.png" width="48"> | **파인애플 고기꼬치** | 고기 ×1 | 파인애플 ×1 | 고추 ×1 |  |  |
| <img src="assets/icons/mushroomsoup.png" width="48"> | **버섯 크림수프** | 동굴 버섯 ×2 | 우유 ×1 | 감자 ×1 |  |  |
| <img src="assets/icons/gratin.png" width="48"> | **감자 그라탕** | 감자 ×2 | 우유 ×1 | 달걀 ×1 |  |  |
| <img src="assets/icons/gyeranjjim.png" width="48"> | **계란찜** | 달걀 ×2 | 우유 ×1 |  |  |  |
| <img src="assets/icons/fishomelette.png" width="48"> | **생선 오믈렛** | 청어 또는 병어 ×1 | 달걀 ×2 | 고추 ×1 |  |  |
| <img src="assets/icons/pancake.png" width="48"> | **바나나 팬케이크** | 바나나 ×1 | 달걀 ×2 | 우유 ×1 |  |  |
| <img src="assets/icons/compote.png" width="48"> | **꿀 과일 조림** | 딸기 ×2 | 망고 ×1 | 꿀 ×1 |  |  |
| <img src="assets/icons/ojingeobokkeum.png" width="48"> | **오징어볶음** | <img src="assets/icons/squid.png" width="20"> 오징어 ×1 | 고추 ×1 | <img src="assets/icons/onion.png" width="20"> 양파 ×1 |  |  |
| <img src="assets/icons/pajeon.png" width="48"> | **해물파전** | <img src="assets/icons/flour.png" width="20"> 밀가루 ×1 | <img src="assets/icons/squid.png" width="20"> 오징어 ×1 | <img src="assets/icons/shrimp.png" width="20"> 새우 ×1 | 달걀 ×1 |  |
| <img src="assets/icons/sukhoe.png" width="48"> | **문어숙회** | <img src="assets/icons/octopus.png" width="20"> 문어 ×1 | 고추 ×1 |  |  | 수영 빨라짐 |
| <img src="assets/icons/kimbap.png" width="48"> | **참치김밥** | <img src="assets/icons/rice.png" width="20"> 쌀 ×1 | <img src="assets/icons/laver.png" width="20"> 김 ×1 | <img src="assets/icons/tuna.png" width="20"> 참치 ×1 | 달걀 ×1 |  |
| <img src="assets/icons/jumeokbap.png" width="48"> | **주먹밥** | <img src="assets/icons/rice.png" width="20"> 쌀 ×1 | <img src="assets/icons/laver.png" width="20"> 김 ×1 | 연어 또는 고등어 ×1 |  |  |
| <img src="assets/icons/kimchijjigae.png" width="48"> | **김치찌개** | <img src="assets/icons/cabbage.png" width="20"> 배추 ×1 | 고추 ×1 | 고기 ×1 | <img src="assets/icons/garlic.png" width="20"> 마늘 ×1 | 달리기 빨라짐 |
| <img src="assets/icons/sujebi.png" width="48"> | **수제비** | <img src="assets/icons/flour.png" width="20"> 밀가루 ×1 | 감자 ×1 | <img src="assets/icons/garlic.png" width="20"> 마늘 ×1 |  |  |
| <img src="assets/icons/friedrice.png" width="48"> | **새우 볶음밥** | <img src="assets/icons/rice.png" width="20"> 쌀 ×1 | <img src="assets/icons/shrimp.png" width="20"> 새우 ×1 | 달걀 ×1 | <img src="assets/icons/onion.png" width="20"> 양파 ×1 |  |
| <img src="assets/icons/garlicshrimp.png" width="48"> | **마늘 버터 새우구이** | <img src="assets/icons/shrimp.png" width="20"> 새우 ×2 | <img src="assets/icons/garlic.png" width="20"> 마늘 ×1 | 우유 ×1 |  |  |
| <img src="assets/icons/tunasteak.png" width="48"> | **참치 스테이크** | <img src="assets/icons/tuna.png" width="20"> 참치 ×1 | <img src="assets/icons/garlic.png" width="20"> 마늘 ×1 | 감자 ×1 |  | 숨 오래 참기 |

### 주서기 음료 (7종)

| 그림 | 요리 | 재료 1 | 재료 2 | 재료 3 | 재료 4 | 효과 |
|:-:|---|---|---|---|---|---|
| <img src="assets/icons/bananamilk.png" width="48"> | **바나나 우유** | 바나나 ×2 | 우유 ×1 |  |  |  |
| <img src="assets/icons/strawmilk.png" width="48"> | **딸기 우유** | 딸기 ×2 | 우유 ×1 |  |  |  |
| <img src="assets/icons/hwachae.png" width="48"> | **수박 화채** | 수박 ×1 | 딸기 ×1 | 빨간 베리 ×1 | 우유 ×1 |  |
| <img src="assets/icons/lassi.png" width="48"> | **망고 라씨** | 망고 ×2 | 우유 ×1 |  |  |  |
| <img src="assets/icons/punch.png" width="48"> | **파인애플 펀치** | 파인애플 ×1 | 코코넛 ×1 | 빨간 베리 ×2 |  | 수영 빨라짐 |
| <img src="assets/icons/goldenmilk.png" width="48"> | **골든 밀크** | 강황 ×1 | 꿀 ×1 | 우유 ×1 |  | 하트 추가 |
| <img src="assets/icons/berryade.png" width="48"> | **베리 에이드** | 빨간 베리 ×2 | 딸기 ×1 | 코코넛 ×1 |  |  |

## 새 재료와 씨앗

| 그림 | 이름 | 얻는 곳 |
|:-:|---|---|
| <img src="assets/icons/squid.png" width="48"> | **오징어** | 낚시 |
| <img src="assets/icons/shrimp.png" width="48"> | **새우** | 낚시 |
| <img src="assets/icons/octopus.png" width="48"> | **문어** | 낚시(희귀) |
| <img src="assets/icons/tuna.png" width="48"> | **참치** | 금속 낚싯대 낚시(희귀) |
| <img src="assets/icons/rice.png" width="48"> | **쌀** | 나무통, 낚시 소포 |
| <img src="assets/icons/flour.png" width="48"> | **밀가루** | 나무통, 낚시 소포 |
| <img src="assets/icons/laver.png" width="48"> | **김** | 제작: 해초 3 -> 김 1 |
| <img src="assets/icons/garlic.png" width="48"> | **마늘** | 밭(마늘 씨앗) |
| <img src="assets/icons/onion.png" width="48"> | **양파** | 밭(양파 씨앗) |
| <img src="assets/icons/cabbage.png" width="48"> | **배추** | 밭(배추 씨앗) |
| <img src="assets/icons/seed_garlic.png" width="48"> | **마늘 씨앗** | 나무통 |
| <img src="assets/icons/seed_onion.png" width="48"> | **양파 씨앗** | 나무통 |
| <img src="assets/icons/seed_cabbage.png" width="48"> | **배추 씨앗** | 나무통 |

## 설치 (완성 후)

1. [RaftModding](https://www.raftmodding.com/loader)에서 RML 런처를 받아 실행합니다.
2. `pwsh tools/build.ps1`로 만든 `dist/RaftMoreFoods.rmod`를 Raft 설치 폴더의 `mods` 폴더에 넣습니다.
3. 런처의 Play로 게임을 켭니다.

멀티플레이에서는 **모든 플레이어가 같은 버전을 설치**해야 합니다.

## 아이템 보호 (꼭 읽어 주세요)

- 이 모드를 쓰던 월드를 **모드 없이(원래 Raft로) 열고 저장하면**, 원래 게임이 모드 아이템(새 재료·요리·레시피 종이)을 모르기 때문에 그 아이템들이 빠진 채 저장돼요. 모든 Raft 모드에 해당하는 원래 게임의 동작이에요.
- 게임은 꼭 모드 로더(RML)로 하나만 켜 주세요. Steam에서 Raft를 바로 켜면 모드가 불러와지지 않아요.
- 그래서 이 모드는 월드를 열 때마다 마지막 저장본을 `%USERPROFILE%\AppData\LocalLow\Redbeet Interactive\Raft\RMF_backups\<월드 이름>\`에 따로 복사해 둬요(월드마다 최근 10개). 아이템이 사라졌다면 게임을 끄고, 이 백업 폴더의 파일을 월드 폴더의 `-Latest` 저장본 자리에 되돌리면 돼요.
- 어려움 모드에서 혼자 쓰러졌다면 F10 콘솔에 `rmf_revive`를 입력하면 인벤토리 그대로 일어나요.

## 개발 단계

| 단계 | 내용 | 상태 |
|---|---|---|
| 1 | 아이템, 아이콘, 조리 레시피, 레시피 종이와 드랍, 작물 | 첫 빌드, 게임 확인 대기 |
| 2 | 손에 든 모습과 조리대 위 모습을 같은 그림체의 입체 모델로 교체 | 예정 |

1단계에서는 손에 든 모습을 비슷한 원래 게임 모델로 대신합니다.

## 폴더

- `spec.json`: 요리, 재료, 드랍 확률 사양
- `assets/icons/`: 가방 아이콘(`<id>.png`)과 레시피 종이 아이콘(`recipe_<id>.png`), 256x256 PNG
- `src/`: 모드 코드(`RaftMoreFoods.cs`)와 `modinfo.json`
- `tools/build.ps1`: `.rmod` 파일 만들기
- `docs/`: 설계 메모

## 만든 방식

- **메뉴, 재료, 드랍 방식, 그림체:** 이건우([@ge-onu](https://github.com/ge-onu))가 정하고 확인했습니다.
- **코드, 사양 정리, 아이콘:** AI 에이전트(Aside, Claude)가 만들었습니다. 아이콘은 AI 이미지 생성으로 그렸습니다.
- **원본 자료를 넣지 않음:** 게임 원본 코드, 원본 이미지, 다른 사람이 만든 모드는 이 레포에 넣지 않습니다.

Raft는 Redbeet Interactive의 게임입니다. 이 모드는 공식 모드가 아닙니다.
