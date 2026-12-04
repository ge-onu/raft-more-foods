# Raft More Foods

**한국어** | [English](README.en.md)

Raft(Steam)에 한식 위주의 요리 40종과 새 재료, 작물을 더하는 모드입니다. Raft Mod Loader(RML)로 실행합니다.

![요리 40종](docs/showcase.png)

> 상태: **0.7.34**. 요리, 재료, 작물, 레시피 종이, 손에 든 모습(3D 모델)까지 게임에서 확인했고, 함께 플레이할 수 있습니다. 게임 언어가 한국어면 한국어로, 그 밖의 언어면 영어로 나옵니다.

## 추가되는 것

- **요리 40종**: 냄비 요리 33종, 주서기 음료 7종. 매운탕, 미역국, 김치찌개, 참치김밥, 해물파전 같은 한식이 중심입니다.
- **새 재료 10종**: 오징어, 새우, 문어, 참치, 쌀, 밀가루, 김, 마늘, 양파, 배추
- **씨앗 4종과 작물 4종**: 마늘, 양파, 배추, 벼(볍씨). 작물 밭에 심어 기릅니다.
- **구이 4종**: 오징어구이, 새우구이, 문어구이, 참치구이. 날 해산물을 석쇠에 올려 굽습니다.
- **레시피 종이 40장**: 요리마다 한 장씩. 조리대 레시피 판이나 벽에 붙이면 그 요리 만드는 법을 배웁니다.
- **효과 요리 10종**: 원래 게임의 효과(빨리 달리기, 빨리 헤엄치기, 숨 오래 참기, 하트 추가)를 그대로 씁니다.

## 설치

1. [RaftModding](https://www.raftmodding.com/loader)에서 RML 런처를 받아 한 번 실행합니다.
2. [Releases](https://github.com/ge-onu/raft-more-foods/releases/latest)에서 `RaftMoreFoods.rmod`를 받아 Raft 설치 폴더의 `mods` 폴더에 넣습니다.
3. 런처의 Play로 게임을 켭니다.

함께 플레이할 때는 **모든 플레이어가 같은 버전을 설치**해야 합니다.

> **다른 모드와 함께 플레이할 때:** Raft More Foods는 다른 모드 없이 혼자서도 동작합니다. 다만 호스트가 '모든 플레이어 필수' 모드를 함께 켜 두었다면(예: [Advanced Basic Cultivation](https://www.raftmodding.com/mods/abc), 고추·강황·주니퍼·동굴 버섯 등을 밭에 심게 해 주는 모드), 손님도 같은 모드를 같은 버전으로 설치해야 접속할 수 있습니다. 이 모드의 재료는 원래 게임에서도 모두 구할 수 있어서, 재배 모드는 편의용입니다.


## 자동 업데이트

- 게임을 켜면 GitHub에 올라온 최신 버전을 확인합니다.
- 새 버전이 있으면 오른쪽 아래에 받는 중 알림(진행률 %)이 뜨고, `mods` 폴더의 모드 파일을 새 버전으로 바꿉니다.
- 새 버전은 **게임을 껐다 다시 켜야 적용**됩니다. 함께 하는 사람도 다시 켜야 버전이 맞습니다.
- 받기에 실패하면 알림으로 알려 주고, 다음에 게임을 켤 때 다시 시도합니다.

## 요리 목록

냄비나 주서기에 재료를 넣으면 만들어집니다. "A 또는 B"는 둘 중 아무거나 섞어서 넣어도 됩니다. <img src="assets/icons/rice.png" width="20"> 그림이 붙은 것은 이 모드의 새 재료입니다.

### 냄비 요리 (33종)

| 그림 | 요리 | 재료 | 배고픔 | 목마름 | 추가 배고픔 | 효과 |
|:-:|---|---|:-:|:-:|:-:|---|
| <img src="assets/icons/maeuntang.png" width="48"> | **매운탕** | 고등어 또는 틸라피아 ×2, 고추 ×1, 감자 또는 비트 ×1 | 40 | 5 | 45 | 달리기 25% 빨라짐 (10분) |
| <img src="assets/icons/curry.png" width="48"> | **카레라이스** | 고기 또는 닭다리 ×1, 강황 ×1, 감자 ×1, <img src="assets/icons/rice.png" width="20"> 쌀 ×1 | 55 | 0 | 65 |  |
| <img src="assets/icons/fishcurry.png" width="48"> | **코코넛 생선 카레** | 청어 또는 병어 ×2, 코코넛 ×1, 강황 ×1 | 40 | 10 | 50 |  |
| <img src="assets/icons/miyeokguk.png" width="48"> | **미역국** | 은빛 해조류 ×1, 고기 ×1, 감자 ×1 | 25 | 10 | 30 | 하트 25 추가 (시간 제한 없음) |
| <img src="assets/icons/baeksuk.png" width="48"> | **닭백숙** | 닭다리 ×2, 주니퍼 ×1, 감자 ×1 | 45 | 15 | 60 |  |
| <img src="assets/icons/dakbokkeum.png" width="48"> | **닭볶음탕** | 닭다리 ×2, 고추 ×1, 감자 ×1 | 55 | 0 | 60 |  |
| <img src="assets/icons/honeychicken.png" width="48"> | **허니 치킨** | 닭다리 ×2, 꿀 ×1, 고추 ×1 | 55 | 0 | 60 |  |
| <img src="assets/icons/salmonsteak.png" width="48"> | **연어 스테이크** | 연어 ×1, 강황 ×1, 감자 ×1, 빨간 베리 ×1 | 45 | 5 | 55 | 숨 오래 참기 (10분) |
| <img src="assets/icons/salmonbutter.png" width="48"> | **연어 버터구이** | 연어 ×1, 우유 ×1, 감자 ×1 | 40 | 5 | 45 | 숨 오래 참기 (10분) |
| <img src="assets/icons/catfishjorim.png" width="48"> | **메기 조림** | 메기 ×1, 고추 ×1, 비트 ×1 | 50 | 0 | 55 |  |
| <img src="assets/icons/mackerelset.png" width="48"> | **고등어 구이 정식** | 고등어 ×2, 감자 ×1, 은빛 해조류 ×1 | 50 | 5 | 55 |  |
| <img src="assets/icons/tilapiajjim.png" width="48"> | **틸라피아 버섯찜** | 틸라피아 ×2, 동굴 버섯 ×1, 주니퍼 ×1 | 45 | 10 | 50 |  |
| <img src="assets/icons/sharkjeongol.png" width="48"> | **상어 전골** | 상어고기 ×1, 동굴 버섯 ×1, 우유 ×1, 감자 ×1 | 50 | 10 | 60 |  |
| <img src="assets/icons/sharkfin.png" width="48"> | **상어 지느러미 수프** | 상어고기 ×1, 은빛 해조류 ×1, 동굴 버섯 ×1, 달걀 ×1 | 35 | 10 | 50 | 하트 25 추가 (시간 제한 없음) |
| <img src="assets/icons/bokjiri.png" width="48"> | **복어 지리** | 독복어 머리 ×1, 은빛 해조류 ×1, 주니퍼 ×1, 감자 ×1 | 35 | 30 | 60 |  |
| <img src="assets/icons/jangjorim.png" width="48"> | **장조림** | 고기 ×1, 비트 ×2, 꿀 ×1 | 45 | 0 | 70 |  |
| <img src="assets/icons/skewer.png" width="48"> | **파인애플 고기꼬치** | 고기 ×1, 파인애플 ×1, 고추 ×1 | 40 | 15 | 45 |  |
| <img src="assets/icons/mushroomsoup.png" width="48"> | **버섯 크림수프** | 동굴 버섯 ×2, 우유 ×1, 감자 ×1 | 40 | 15 | 45 |  |
| <img src="assets/icons/gratin.png" width="48"> | **감자 그라탕** | 감자 ×2, 우유 ×1, 달걀 ×1 | 40 | 5 | 45 |  |
| <img src="assets/icons/gyeranjjim.png" width="48"> | **계란찜** | 달걀 ×2, 우유 ×1 | 35 | 10 | 40 |  |
| <img src="assets/icons/fishomelette.png" width="48"> | **생선 오믈렛** | 청어 또는 병어 ×1, 달걀 ×2, 고추 ×1 | 40 | 0 | 55 |  |
| <img src="assets/icons/pancake.png" width="48"> | **바나나 팬케이크** | 바나나 ×1, 달걀 ×2, 우유 ×1 | 45 | 0 | 55 |  |
| <img src="assets/icons/compote.png" width="48"> | **꿀 과일 조림** | 딸기 ×2, 망고 ×1, 꿀 ×1 | 35 | 20 | 55 |  |
| <img src="assets/icons/ojingeobokkeum.png" width="48"> | **오징어볶음** | <img src="assets/icons/squid.png" width="20"> 오징어 ×1, 고추 ×1, <img src="assets/icons/onion.png" width="20"> 양파 ×1 | 45 | 0 | 55 |  |
| <img src="assets/icons/pajeon.png" width="48"> | **해물파전** | <img src="assets/icons/flour.png" width="20"> 밀가루 ×1, <img src="assets/icons/squid.png" width="20"> 오징어 ×1, <img src="assets/icons/shrimp.png" width="20"> 새우 ×1, 달걀 ×1 | 55 | 0 | 65 |  |
| <img src="assets/icons/sukhoe.png" width="48"> | **문어숙회** | <img src="assets/icons/octopus.png" width="20"> 문어 ×1, 고추 ×1 | 40 | 5 | 50 | 헤엄 25% 빨라짐 (10분) |
| <img src="assets/icons/kimbap.png" width="48"> | **참치김밥** | <img src="assets/icons/rice.png" width="20"> 쌀 ×1, <img src="assets/icons/laver.png" width="20"> 김 ×1, <img src="assets/icons/tuna.png" width="20"> 참치 ×1, 달걀 ×1 | 60 | 0 | 75 |  |
| <img src="assets/icons/jumeokbap.png" width="48"> | **주먹밥** | <img src="assets/icons/rice.png" width="20"> 쌀 ×1, <img src="assets/icons/laver.png" width="20"> 김 ×1, 연어 또는 고등어 ×1 | 40 | 0 | 50 |  |
| <img src="assets/icons/kimchijjigae.png" width="48"> | **김치찌개** | <img src="assets/icons/cabbage.png" width="20"> 배추 ×1, 고추 ×1, 고기 ×1, <img src="assets/icons/garlic.png" width="20"> 마늘 ×1 | 45 | 5 | 50 | 달리기 25% 빨라짐 (10분) |
| <img src="assets/icons/sujebi.png" width="48"> | **수제비** | <img src="assets/icons/flour.png" width="20"> 밀가루 ×1, 감자 ×1, <img src="assets/icons/garlic.png" width="20"> 마늘 ×1 | 40 | 15 | 45 |  |
| <img src="assets/icons/friedrice.png" width="48"> | **새우 볶음밥** | <img src="assets/icons/rice.png" width="20"> 쌀 ×1, <img src="assets/icons/shrimp.png" width="20"> 새우 ×1, 달걀 ×1, <img src="assets/icons/onion.png" width="20"> 양파 ×1 | 55 | 0 | 60 |  |
| <img src="assets/icons/garlicshrimp.png" width="48"> | **마늘 버터 새우구이** | <img src="assets/icons/shrimp.png" width="20"> 새우 ×2, <img src="assets/icons/garlic.png" width="20"> 마늘 ×1, 우유 ×1 | 45 | 5 | 55 |  |
| <img src="assets/icons/tunasteak.png" width="48"> | **참치 스테이크** | <img src="assets/icons/tuna.png" width="20"> 참치 ×1, <img src="assets/icons/garlic.png" width="20"> 마늘 ×1, 감자 ×1 | 50 | 5 | 55 | 숨 오래 참기 (10분) |

### 주서기 음료 (7종)

| 그림 | 요리 | 재료 | 배고픔 | 목마름 | 추가 목마름 | 효과 |
|:-:|---|---|:-:|:-:|:-:|---|
| <img src="assets/icons/bananamilk.png" width="48"> | **바나나 우유** | 바나나 ×2, 우유 ×1 | 10 | 45 | 50 |  |
| <img src="assets/icons/strawmilk.png" width="48"> | **딸기 우유** | 딸기 ×2, 우유 ×1 | 10 | 45 | 50 |  |
| <img src="assets/icons/hwachae.png" width="48"> | **수박 화채** | 수박 ×1, 딸기 ×1, 빨간 베리 ×1, 우유 ×1 | 10 | 70 | 50 |  |
| <img src="assets/icons/lassi.png" width="48"> | **망고 라씨** | 망고 ×2, 우유 ×1 | 10 | 45 | 55 |  |
| <img src="assets/icons/punch.png" width="48"> | **파인애플 펀치** | 파인애플 ×1, 코코넛 ×1, 빨간 베리 ×2 | 5 | 30 | 35 | 헤엄 25% 빨라짐 (10분) |
| <img src="assets/icons/goldenmilk.png" width="48"> | **골든 밀크** | 강황 ×1, 꿀 ×1, 우유 ×1 | 5 | 25 | 35 | 하트 25 추가 (시간 제한 없음) |
| <img src="assets/icons/berryade.png" width="48"> | **베리 에이드** | 빨간 베리 ×2, 딸기 ×1, 코코넛 ×1 | 5 | 55 | 45 |  |

## 새 재료와 씨앗

| 그림 | 이름 | 얻는 곳 |
|:-:|---|---|
| <img src="assets/icons/squid.png" width="48"> | **오징어** | 미끼 없이 낚시할 때 8% |
| <img src="assets/icons/shrimp.png" width="48"> | **새우** | 미끼 없이 낚시할 때 8% |
| <img src="assets/icons/octopus.png" width="48"> | **문어** | 미끼 없이 낚시할 때 3% |
| <img src="assets/icons/tuna.png" width="48"> | **참치** | 금속 낚싯대로 미끼 없이 낚시할 때 3% |
| <img src="assets/icons/rice.png" width="48"> | **쌀** | 떠다니는 나무통 10% (1~3개), 벼 수확 |
| <img src="assets/icons/flour.png" width="48"> | **밀가루** | 떠다니는 나무통 10% (1~3개) |
| <img src="assets/icons/laver.png" width="48"> | **김** | 제작 메뉴의 음식 탭: 바다덩굴 3개 -> 김 1개 |
| <img src="assets/icons/garlic.png" width="48"> | **마늘** | 밭(마늘 씨앗) |
| <img src="assets/icons/onion.png" width="48"> | **양파** | 밭(양파 씨앗) |
| <img src="assets/icons/cabbage.png" width="48"> | **배추** | 밭(배추 씨앗) |
| <img src="assets/icons/seed_garlic.png" width="48"> | **마늘 씨앗** | 떠다니는 나무통 5% (1~2개), 마늘 수확 |
| <img src="assets/icons/seed_onion.png" width="48"> | **양파 씨앗** | 떠다니는 나무통 5% (1~2개), 양파 수확 |
| <img src="assets/icons/seed_cabbage.png" width="48"> | **배추 씨앗** | 떠다니는 나무통 5% (1~2개), 배추 수확 |
| <img src="assets/icons/seed_rice.png" width="48"> | **볍씨** | 떠다니는 나무통 5% (1~2개), 벼 수확 |

- 낚시 확률은 미끼를 달지 않았을 때만 적용됩니다. 미끼 낚시는 원래 게임 그대로입니다.
- 작물은 원래 게임의 비트처럼 자라고, 다 자란 것을 거두면 작물과 씨앗 1개가 함께 나옵니다.
- 날 해산물(오징어, 새우, 문어, 참치)은 그냥 먹을 수도 있습니다.

## 구이

| 그림 | 이름 | 만드는 법 |
|:-:|---|---|
| <img src="assets/icons/grilled_squid.png" width="48"> | **오징어구이** | 오징어를 석쇠에 굽기 |
| <img src="assets/icons/grilled_shrimp.png" width="48"> | **새우구이** | 새우를 석쇠에 굽기 |
| <img src="assets/icons/grilled_octopus.png" width="48"> | **문어구이** | 문어를 석쇠에 굽기 |
| <img src="assets/icons/grilled_tuna.png" width="48"> | **참치구이** | 참치를 석쇠에 굽기 |

## 레시피 종이 얻는 곳

- **효과 없는 요리 30장**: 원래 게임에서 레시피가 나오는 드롭 표(떠다니는 나무통, 섬, 버려진 뗏목 상자 등)에 원래 레시피와 같은 비율로 섞여 나옵니다. 원래 게임에서 '레시피가 나올 확률' 자체는 그대로입니다.
- **효과 요리 10장**: 원래 게임처럼 교역소(Trading Post)에서 팝니다. 값은 원래 게임 레시피와 같습니다.

## 아이템 보호 (꼭 읽어 주세요)

- 이 모드를 쓰던 월드를 **모드 없이(원래 Raft로) 열고 저장하면**, 원래 게임이 모드 아이템(새 재료, 요리, 레시피 종이)을 모르기 때문에 그 아이템들이 빠진 채 저장됩니다. 모든 Raft 모드에 해당하는 원래 게임의 동작입니다.
- 게임은 꼭 모드 로더(RML)로 하나만 켜 주세요. Steam에서 Raft를 바로 켜면 모드가 불러와지지 않습니다.
- 그래서 이 모드는 월드를 열 때마다 마지막 저장본을 `%USERPROFILE%\AppData\LocalLow\Redbeet Interactive\Raft\RMF_backups\<월드 이름>\`에 따로 복사해 둡니다(월드마다 최근 10개). 아이템이 사라졌다면 게임을 끄고, 이 백업 폴더의 파일을 월드 폴더의 `-Latest` 저장본 자리에 되돌리면 됩니다.
- 가방(인벤토리)은 월드가 아니라 각자 PC의 `User\User_<id>\Player\RGD_Users.rgd`에 저장됩니다. 이 파일도 월드를 열 때마다 `RMF_backups\_player\`에 복사해 둡니다(최근 20개). 함께 하는 손님 PC에서도 백업됩니다.

## 콘솔 명령 (F10)

| 명령 | 하는 일 |
|---|---|
| `rmf_list` | 요리와 재료 id 목록 |
| `rmf_steam <0~1>` | 요리에서 나는 김(연기) 양 조절 (0=없음, 1=원래만큼) |

아이템을 바로 받는 시험용 명령은 개발용이라 일반 배포 버전에서는 동작하지 않습니다.

## 폴더

- `src/`: 모드 코드(`RaftMoreFoods.cs`), 설명 파일(`desc.txt` 한국어, `desc.en.txt` 영어), 손에 든 모습과 요리 배치 설정(`poses.txt`, `dishes.txt`), `modinfo.json`
- `assets/icons/`: 가방 아이콘(`<id>.png`)과 레시피 종이 아이콘(`recipe_<id>.png`)
- `assets/models/`: 재료, 요리, 작물 3D 모델(GLB)
- `tools/build.ps1`: `.rmod` 파일 만들기 (`pwsh tools/build.ps1` -> `dist/RaftMoreFoods.rmod`)
- `docs/`: 설계 메모와 소개 그림
- 요리 수치와 재료의 기준은 `src/RaftMoreFoods.cs`의 `Data`입니다. `spec.json`은 초기 설계 메모라 지금 수치와 다를 수 있습니다.

## 만든 방식

- **메뉴, 재료, 드롭 방식, 그림체:** 이건우([@ge-onu](https://github.com/ge-onu))가 정하고 게임에서 확인했습니다.
- **코드, 사양 정리, 아이콘:** AI 에이전트(Aside, Claude)가 만들었습니다. 아이콘은 AI 이미지 생성으로 그렸고, 3D 모델은 AI 3D 생성 도구로 만들었습니다.
- **원본 자료를 넣지 않음:** 게임 원본 코드, 원본 이미지, 다른 사람이 만든 모드는 이 레포에 넣지 않습니다.

Raft는 Redbeet Interactive의 게임입니다. 이 모드는 공식 모드가 아닙니다. 라이선스: MIT.
