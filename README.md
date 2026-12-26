# PlanetGauge
<img width="2559" height="1439" alt="스크린샷 2026-12-23 000932" src="https://github.com/user-attachments/assets/cdc733e6-f442-42cb-946e-a8186399b579" />


ADOFAI에 체력 시스템을 추가하는 모드입니다.
Unitymodmanager로 적용되는데에 특화되어 있습니다.

# SHOWCASE

https://youtu.be/9wnumJ3Zu3s


더 자세한 설명은 Notion 링크를 참조해주세요.
- [한국어 가이드](https://app.notion.com/p/Planetgauge-43eed353433f80c09c3dc0589c150e1b?source=copy_link)
- [English Guide](https://app.notion.com/p/Planetgauge-English-Guide-43eed353433f80479e9adc70c86f3462?source=copy_link)

# 모드 설치 
https://adof.ai/mod 를 참고해주세요.

해당 방법을 통하여 https://github.com/Planetlith/PlanetGauge/releases 에서 Planetgauge 모드 zip파일을 다운받고, 해당 Zip 파일을 위 설치 방법을 통하여 설치해주세요.

# 사용 방법
<img width="615" height="137" alt="image" src="https://github.com/user-attachments/assets/63a66c1b-feae-40ec-a662-c8df9b549291" />

모드를 적용한 후 레벨 에디터를 들어가면 실패 방지 아이콘 위에 체력 바가 뜹니다.
해당 체력 바를 눌러 PlanetGauge를 활성화할 수 있습니다.
체력 바가 무지개로 빛난다면 활성화 성공!

# Gauge Detail


| 판정                      | 증감치   |
| ----------------------- | ----- |
| 절대정확 / 정확               | +0.1  |
| 빠름 / 느림                 | \-0.8 |
| 빠름! / 느림!               | \-1.5 |
| 매우 빠름!                  | \-3   |
| 실패 판정(놓침/과부하)           | \-6   |
| 정확(X-Planetgauge 활성화 시) | \-0.2 |
  
해당 수치는 업데이트에 따라, 인게임 속성에 따라 변동될 수 있습니다.

# PlanetGauge 설정 이벤트
<img width="500" height="868" alt="wip_setgauge" src="https://github.com/user-attachments/assets/5bf46a38-33f6-4d96-a6bf-c763351ea0a9" />

* PlanetGauge 게임플레이에 영향을 주는 속성들을 설정할 수 있습니다.

# 속성 설정에 따른 체력바 변형
* 게이지 속성에 따라 체력과 텍스트의 색상과 특징이 변화합니다.
* 속성이 다음과 같이 기재됩니다. 아래는 그 예시입니다.

> - 체력 회복 차단/정지: Increase Disabled / Increase Frozen
> - 체력 감소 정지: Decrease Frozen
> - 게이지 정지: Gauge Frozen
> - 체력 회복량 증폭: Increase Amplified
> - 체력 감소량 증폭: Decrease Amplified
> - 체력 증감량 증폭: Rate Amplified
> - 100% 미만의 증감률: Increase/Decrease/Rate Reduced
> - 체력 표시 차단: Blindfolded 
> - 실패방지 해제: No-Fail Disabled (*PlanetGauge 모드의 실패방지만 해제됩니다.)
> - 체력 상한 설정: Increase Limited
> - X-PlanetGauge(모드 설정 속성)
>
> - 체력 강제 회복: N/A(속성 기재 없음)
> - 게이지 HUD 숨기기: N/A(속성 기재 없음)

# 커스텀 스킨
<img width="955" height="502" alt="image" src="https://github.com/user-attachments/assets/df13d313-be88-46a1-8f03-48f59429ba25" />

직접 PNG 사진을 넣어 커스텀 스킨을 만들 수 있습니다.
게이지 틀까지 넣어 게이지를 장식할 수 있습니다.
+게이지 소모 방법을 수직/수평으로 나누어 다양한 게이지 설정이 가능합니다.

# 알아두면 좋은 거
- GUI 창의 설정에서 체력 텍스트를 소수점 단위까지 표시할 수 있습니다.(Show decimal health)
- 위치 독립화(Independent position)를 켜면 화면 중앙 기준 X/Y를 직접 설정할 수 있습니다.
- Shift+F3로 디버그를 켤 수 있습니다.
- 게이지랑 무적모드를 동시에 켜서 게이지 폭사 후에도 게임을 계속하실 수 있습니다.
- 사전 경고 각도 오프셋(체력 강제 회복) 변수는 음수 각도로만 설정할 수 있습니다.
- 증가/감소율 설정을 0%로 만들면 Frozen 속성으로 변합니다.

- 인게임에서 게이지 온오프 아이콘도 같이 체력이 변화합니다.
- 커스텀 게이지 스킨은 일부 게이지 애니메이션의 영향을 받지 않습니다.
- 레벨 클리어 시 Blindfolded가 자동으로 해제되며, HUD 불투명도가 50%로 변합니다.

# 난이도 조정 
다음과 같은 레벨들에서 난이도가 다소 낮아집니다.
- 밀도가 낮은 레벨(클래식 추천 레벨, 공식 레벨)
- 마법진 등으로 체력 회복 및 쉬는 구간이 존재하는 레벨(R, Inferno, Maelstrom)
- 실수 몇번만 없으면 클리어되는 레벨(4분 이상의 긴 레벨)

다음과 같은 레벨들에서 난이도가 다소 높아집니다.
- 전체적인 밀도가 높은 레벨(U난이도 이상의 고난도의 커스텀 레벨)
- 특정 파트에 난이도가 몰빵된 레벨(전형적인 후살 레벨들)
- 판정이 많이 튀는 레벨(개박 레벨들)

# 이런 분들에게 추천합니다
- 손풀기 혹은 라이트하게 게임을 플레이하고 싶으신 분들
- 고레벨 챌린지를 하고 싶으신 분들
- 레벨을 연습할 때 부족한 곳을 찾고 싶으신 분들
- 이미 깬 맵을 다시 찍먹하고 싶은데 무적모드는 별로라고 생각하시는 분들
- 판정을 전체적으로 개선하고 싶으신 분들
- 맵에 체력시스템을 편하게 추가하고 싶으신 분들

---
### 기타
생성형 인공지능 사용 고지
- 코드 생성 및 이에 기반하는 HUD(코드) - AI 50% 이상 사용
- Assets 폴더 내의 모든 에셋(그림) - AI 미사용

- PlanetGauge 기본 폰트 - 이사만루 볼드체(esamanru (저작권자:㈜공게임즈)
