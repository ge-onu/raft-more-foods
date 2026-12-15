# Raft More Batteries

> **이 모드는 새 레포로 옮겼습니다: [ge-onu/raft-more-batteries](https://github.com/ge-onu/raft-more-batteries)** (2026-12-15)
> 최신 설명과 릴리스는 새 레포에서 봐 주세요. 이 폴더는 이미 설치된 0.2.1이 자동 업데이트를 확인하는 주소(`version.txt`)라서 남겨 둡니다.
>
> **Moved to [ge-onu/raft-more-batteries](https://github.com/ge-onu/raft-more-batteries).** This folder stays only so existing 0.2.1 installs can keep checking for updates.


**한국어** | [English](#english)

![Raft More Batteries](src/banner.jpg)

충전 걱정을 덜어 주는 Raft(Steam) 배터리 모드입니다. 낮에 스스로 충전되는 **태양광 배터리**와, 꽂아 두면 닳지 않는 **무한 동력 배터리**를 더합니다. [Raft More Foods](../../README.md)와 따로 쓰는 모드이고, 하나만 설치해도 됩니다.

> 상태: **0.2.0**. 두 배터리와 에너지원 모두 게임에서 확인했습니다. 게임 언어가 한국어면 한국어로, 그 밖의 언어면 영어로 나옵니다.

## 추가되는 것

| 아이템 | 하는 일 | 만드는 법 |
|---|---|---|
| **태양광 배터리** | 기계에 꽂아 두면 낮에 스스로 충전됩니다. 낮 한 번이면 빈 배터리가 가득 차고, 기계를 켠 채로 밤까지 씁니다. | 고급 배터리 1, 유리 2, 구리 주괴 2, 회로판 1 |
| **무한 동력 배터리** | 기계에 꽂아 두면 닳지 않고 늘 가득 찬 상태로 동력을 줍니다. | 고급 배터리 1, 정체불명의 에너지원 1 |
| **정체불명의 에너지원** | 무한 동력 배터리의 재료입니다. | 만들 수 없고 낚시로만 얻습니다 |

- **태양광 배터리**는 고급 배터리를 받는 칸이면 어디든 꽂을 수 있습니다. 비가 오거나 밤이면 충전이 멈추고, 지붕 아래와 눈 지역에서도 충전됩니다. 충전 중에는 패널에 초록 불이 켜집니다. 충전 속도는 게임의 하루 길이 설정을 따릅니다.
- **태양광 배터리 배우기**: 연구대에 고급 배터리를 넣어 연구하면 배웁니다(유리, 구리 주괴, 회로판도 연구돼 있어야 합니다).
- **무한 동력 배터리 배우기**: 낚시로 정체불명의 에너지원을 얻은 뒤, 연구대에서 고급 배터리와 에너지원을 둘 다 연구하면 배웁니다.
- **정체불명의 에너지원**은 낚싯대로 물고기를 끌어올릴 때 0.2% 확률로 2~3개 함께 올라옵니다. 가방이 차 있으면 발밑에 떨어집니다.

## 설치

1. [RaftModding](https://www.raftmodding.com/loader)에서 RML 런처를 받아 한 번 실행합니다.
2. [Releases](https://github.com/ge-onu/raft-more-foods/releases)에서 `rmb-v` 로 시작하는 최신 릴리스의 `AdvancedSolarBattery.rmod`를 받아 Raft 설치 폴더의 `mods` 폴더에 넣습니다.
3. 런처의 Play로 게임을 켭니다.

함께 플레이할 때는 **모든 플레이어가 같은 버전을 설치**해야 합니다. 충전은 방장 컴퓨터에서 계산합니다.

> 파일 이름이 `AdvancedSolarBattery.rmod`인 것은 예전 이름(고급 자가발전 배터리) 때문입니다. 이름만 바뀌었고 아이템 번호(24001~24003)는 그대로라 저장 데이터에는 영향이 없습니다.

## 자동 업데이트

- 게임을 켜면 GitHub에 올라온 최신 버전을 확인합니다.
- 새 버전이 있으면 오른쪽 아래에 받는 중 알림(진행률 %)이 뜨고, `mods` 폴더의 모드 파일을 새 버전으로 바꿉니다.
- 새 버전은 **게임을 껐다 다시 켜야 적용**됩니다. 함께 하는 사람도 다시 켜야 버전이 맞습니다.

---

## English

A battery mod for **Raft** (Steam) that takes the worry out of recharging. It adds a **Solar Battery** that charges itself in daylight and an **Infinite Power Battery** that never runs down. It is separate from [Raft More Foods](../../README.en.md); you can install either one on its own. It runs on the **Raft Mod Loader (RML)**.

| Item | What it does | Recipe |
|---|---|---|
| **Solar Battery** | Charges itself in daylight while plugged into a machine. One day fills an empty battery, enough to run through the night. | Advanced Battery 1, Glass 2, Copper Ingot 2, Circuit Board 1 |
| **Infinite Power Battery** | Never drains. Always full while plugged in. | Advanced Battery 1, Mysterious Energy Source 1 |
| **Mysterious Energy Source** | Ingredient for the Infinite Power Battery. | Cannot be crafted. Found only by fishing |

- **Solar Battery** fits any slot that takes an Advanced Battery. It stops charging at night and in rain, and still charges under a roof and in snow. Learn it by researching an Advanced Battery at the Research Table.
- **Infinite Power Battery** is learned at the Research Table once you have researched both an Advanced Battery and a Mysterious Energy Source.
- **Mysterious Energy Source**: 0.2% chance per fish caught to bring up 2 or 3.
- **Install**: put `AdvancedSolarBattery.rmod` from the latest `rmb-v` release on the [Releases](https://github.com/ge-onu/raft-more-foods/releases) page into Raft's `mods` folder. Every player needs the same version.
- **Automatic updates**: the mod checks GitHub when the game starts and downloads new versions. Restart the game to apply them.