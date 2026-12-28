# 레인보우 식스 베가스 한글 패치

## 개요

PC(Steam)판과 Xbox 360판 레인보우 식스 베가스(Tom Clancy's Rainbow Six Vegas)의 한글 패치를 제공하는 프로그램입니다.

## 샘플 이미지
<p align="center">
  <img src="samples/sample1.jpg" width="49%">
  <img src="samples/sample2.jpg" width="49%"><br>
  <img src="samples/sample3.jpg" width="49%">
  <img src="samples/sample4.jpg" width="49%">
</p>

## 패치 내용
* 대부분의 텍스트를 한글로 번역
* 자막 기능을 추가하여 음성에 맞춰 한글 자막이 나옵니다.
* PC판 기존 버그 수정
  * 영상이 4:3으로 눌려 나오던 것을 16:9 화면 전체로 넓힙니다.
  * 멕시코 조차장에서 팀에게 첫 문을 열게 하면 목표 표시가 출발점 옆에 남는 원래 게임의 버그를 고칩니다.
  * 한국어 Windows에서 인트로가 멈추는 문제를 고치고, 런처가 업데이트 확인 없이 게임을 바로 실행하게 합니다.

## 치트 (선택)
필요한 것만 골라 함께 적용할 수 있습니다. 고르지 않으면 한글 패치만 적용합니다.

| 치트 | PC (Steam) | Xbox 360 | 내용 |
|---|:---:|:---:|---|
| 쉬움 난이도 추가 | O | O | 싱글 플레이와 테러리스트 사냥 난이도에 쉬움을 추가합니다. |
| 테러리스트 사냥에 AI 대원 추가 | O | O | 테러리스트 사냥 메뉴에 [팀 설정]을 추가합니다. |
| 장면 선택 모두 열기 | O | O | [장면 선택]의 모든 장면을 엽니다. 저장된 진행 기록은 바꾸지 않습니다. |
| 게임패드 지원 확대 | O | - | Xbox One, DualShock 4, DualSense 패드 설정과 진동을 추가합니다. PlayStation 패드의 진동은 XInput으로 연결했을 때만 동작합니다. |

## 패치 방법

### PC (Steam)
* 게임 폴더를 드래그 & 드롭 합니다.
* 필요하면 치트와 블룸 세기를 선택합니다.
* [한글 패치] 버튼을 눌러 패치를 진행 합니다.
* 원본 파일은 게임 폴더 안의 `R6VegasKoreanPatch.backup` 폴더에 백업되며, [원본 복구] 버튼으로 되돌릴 수 있습니다.

### Xbox 360
* [Xbox 360] 탭에서 원본 ISO 파일, XEX 폴더 또는 GOD 폴더를 드래그 & 드롭 합니다.
* 출력 형식(ISO / GOD / XEX)과 필요한 치트, 블룸 세기를 선택합니다.
* [한글 패치] 버튼을 눌러 패치를 진행 합니다.
* 원본 경로에 _repacked(ISO), _GOD, _XEX 가 붙여져 생성됩니다.
* 재패치시에는 원본파일이 필요합니다.

## 요구사항
* Windows 10 이상
* Xbox 360판은 북미·유럽 공용판(USA, Europe)으로 테스트 되었습니다.

## 다운로드

**[릴리즈 페이지](../../releases)** 에서 다운로드하세요.

본 패치를 다운로드하거나 사용하는 경우 아래의 면책조항 및 이용안내를 확인하고 이에 동의한 것으로 간주합니다.

## 면책조항

본 프로젝트는 비영리 목적의 팬 번역 프로젝트이며, 원작의 저작권은 해당 권리자에게 있습니다.

본 프로젝트는 게임 데이터, 실행 파일 또는 기타 저작권이 있는 원본 데이터를 포함하거나 배포하지 않습니다.

패치를 사용하려면 사용자가 합법적으로 취득한 원본 게임이 필요합니다.

프로젝트 운영자는 본 패치의 사용으로 인해 발생하는 어떠한 손해나 문제에 대해서도 책임을 지지 않습니다.

권리자의 요청이 있을 경우 본 프로젝트는 관련 자료의 공개를 중단하거나 삭제하는 등 필요한 조치를 취할 수 있습니다.

## 라이선스

이 프로젝트는 MIT License를 따릅니다. 자세한 내용은 LICENSE 파일을 참고해 주세요.

Copyright (c) 2026 Gideon

## Third-Party Software

* 이 프로젝트는 NotoSansKR, NotoSerifKR(SIL OFL) 폰트를 사용하고 있습니다.
* extract-xiso (BSD), xdelta3 (Apache 2.0), iso2god-rs (MIT), XexTool v6.3 (xorloser)을 포함합니다.
* This product includes software developed by in <in@fishtank.com>.

자세한 내용은 'docs/THIRD_PARTY_NOTICES.txt' 파일을 참고해 주세요.
