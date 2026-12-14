# 예정 요리 (아직 게임에 넣지 않음)

2026-12-01 기준 준비 자료. 아이콘과 레시피 종이 그림은 `assets/planned/`에 있음.
넣을 때는 `Data.Dishes`에 아래 줄을 그대로 옮기고, 아이콘을 `icons/`로 옮기면 됨.

- 아이템 번호: 23160~23171 (레시피 종이는 +100: 23260~23271)
- 수치는 기존 요리와 맞춤: 접시 요리는 허기 45~60, 국물 요리는 갈증 10~25, 음료는 갈증 45 이상
- 효과(버프)는 기본 없음. 효과를 붙이면 원래 게임처럼 상점 판매 레시피가 됨

| 번호 | id | 이름 | English | 조리 | 그릇 | 재료 | 허기 | 갈증 | 보너스 | 효과 |
|-|-|-|-|-|-|-|-|-|-|-|
| 23160 | bibimbap | 비빔밥 | Bibimbap | pot | bowl | KK:rice 1, Egg 1, KK:cabbage 1, Raw_GenericMeat|Raw_Drumstick 1 | 55 | 10 | 65 |  |
| 23161 | kimchifriedrice | 김치볶음밥 | Kimchi Fried Rice | pot | plate | KK:rice 1, KK:cabbage 1, Chili 1, Egg 1 | 55 | 0 | 60 |  |
| 23162 | bulgogi | 불고기 | Bulgogi | pot | plate | Raw_GenericMeat 1, KK:onion 1, KK:garlic 1, Jar_Honey 1 | 60 | 0 | 70 |  |
| 23163 | jeyuk | 제육볶음 | Spicy Pork | pot | plate | Raw_GenericMeat 1, Chili 1, KK:onion 1, KK:cabbage 1 | 60 | 0 | 65 |  |
| 23164 | mandu | 만두 | Dumplings | pot | plate | KK:flour 1, Raw_GenericMeat 1, KK:cabbage 1, KK:onion 1 | 55 | 0 | 65 |  |
| 23165 | kalguksu | 해물칼국수 | Seafood Kalguksu | pot | bowl | KK:flour 1, KK:shrimp 1, KK:squid 1, KK:garlic 1 | 50 | 20 | 60 |  |
| 23166 | yeonpotang | 연포탕 | Octopus Clear Soup | pot | bowl | KK:octopus 1, KK:garlic 1, KK:onion 1, KK:cabbage 1 | 45 | 25 | 65 | swim(검토) |
| 23167 | shrimptempura | 새우튀김 | Shrimp Tempura | pot | plate | KK:shrimp 2, KK:flour 1, Egg 1 | 45 | 0 | 55 |  |
| 23168 | gimbugak | 김부각 | Laver Chips | pot | plate | KK:laver 2, KK:flour 1, Chili 1 | 30 | 0 | 40 |  |
| 23169 | paella | 해물 파에야 | Seafood Paella | pot | plate | KK:rice 1, KK:shrimp 1, KK:squid 1, Turmeric 1 | 60 | 5 | 70 |  |
| 23170 | borscht | 보르시 | Borscht | pot | bowl | Raw_Beet 2, KK:cabbage 1, KK:onion 1 (또는 고기) | 45 | 20 | 55 |  |
| 23171 | sikhye | 식혜 | Sikhye (Sweet Rice Punch) | juicer | glass | KK:rice 1, Jar_Honey 1, Juniper 1 | 10 | 50 | 50 |  |

## 국물 요리 손 모양용 국물 색(안)
- 비빔밥: 국물 대신 밥 위 고명 그림 원판(soup 이미지)으로 처리
- 해물칼국수 E9DCC0, 연포탕 E8E2CF, 보르시 8E1E3C

## 남은 준비
- 국물 그림(soup_*.png) 4장: 비빔밥, 해물칼국수, 연포탕, 보르시
- 영어 설명문
