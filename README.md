# Foldy

<img src="assets/icons/png/foldy-64.png" width="64" align="right" alt="Foldy icon" />

> **고맙습니다.**
> 오픈소스와 많은 분들의 도움 덕분에 여기까지 왔습니다. 그 고마움을 담아 Foldy를 작은 선물로 드립니다. 누구나 무료로, 편하게 쓰세요.
>
> — CHA SEONG HYUN

**한국어** · [English](README.en.md)

[![CI](https://github.com/chadolkr/Foldy/actions/workflows/ci.yml/badge.svg)](https://github.com/chadolkr/Foldy/actions/workflows/ci.yml) [![CodeQL](https://github.com/chadolkr/Foldy/actions/workflows/codeql.yml/badge.svg)](https://github.com/chadolkr/Foldy/actions/workflows/codeql.yml) [![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/chadolkr/Foldy/badge)](https://scorecard.dev/viewer/?uri=github.com/chadolkr/Foldy)

### Foldy는 파일을 빠르게 찾는 다기능 파일 관리자예요

- **모든 드라이브를 알아서 준비해요.** 내 PC, 회사 드라이브, USB, 메모리 카드, Google Drive까지.
- **설정할 것이 없어요.** 설치하면 끝이에요.
- **컴퓨터를 갑자기 느리게 만들지 않아요.** 다른 프로그램이 바쁘면 살짝 비켜 줘요.

**[⬇ 최신 버전 내려받기 (MSI)](https://github.com/chadolkr/Foldy/releases/latest)** · [Microsoft Store](https://apps.microsoft.com/detail/XP8M2DSPH17Z14) · Windows 10/11 x64 · 무료 오픈소스 (GPL-3.0) · [소개 사이트](https://chadolkr.github.io/Foldy/) · [사용 설명서](assets/help/index.md)

> **English:** Foldy is a free, open-source file manager for Windows that finds files fast on every drive, with no setup. → [Read in English](README.en.md)

![Foldy: 왼쪽은 폴더 분석, 오른쪽은 Git 화면](docs/images/hero.png)

*(모든 화면은 가짜 샘플 폴더로 찍은 실제 Foldy 화면이에요.)*

## 많이 쓰는 기능

자주 쓰는 순서예요. 궁금한 기능만 **자세히 보기**를 눌러 보세요.

### 1. 무엇이든 찾기 · Ctrl+Space

어느 프로그램에서든 Ctrl+Space를 누르고 이름 일부만 치면 바로 나와요. 파일 217만 개에서 **0.003초**. 앱, Windows 설정, 계산도 이 한 칸에서 돼요.

<details>
<summary>자세히 보기</summary>

- **Enter** 열기, **Ctrl+Enter** 들어 있는 폴더 열기, 한 번 클릭은 들어 있는 폴더, 두 번 클릭은 열기.
- "와이파이", "프린터", "장치 관리자"처럼 쉬운 말로 Windows 설정을 찾아요. "다운로드 정리해줘"처럼 말하듯 쳐도 돼요.
- `200*15%`, `5 km to mi`, `32평` 같은 계산·단위 바꾸기. Enter를 누르면 답이 복사돼요.
- Foldy가 꺼져 있어도 떠요. 아주 작은 도우미(약 1MB)가 키 하나만 기다려요.
- 결과는 종류별로 묶여 보이고, 아래로 내리면 계속 나와요.

![무엇이든 찾기](docs/images/quicksearch.png)

[설명서에서 더 보기](assets/help/index.md#무엇이든-찾기)
</details>

### 2. 복사하고 옮기기 · 두 창

왼쪽 창에서 오른쪽 창으로 끌어 놓거나 **Ctrl+Shift+F5**(복사)·**F6**(옮기기). 빠른 병렬 복사가 도는 동안 아이들이 농구해요.

<details>
<summary>자세히 보기</summary>

- 복사하기 전에 빈 공간이 충분한지 먼저 봐요. 모자라면 시작하지 않고 [공간 늘리기]로 안내해요.
- 이름이 겹치면 한 번에 모아서 물어봐요. 덮어쓴 원래 파일은 7일 동안 되살릴 수 있어요.
- 다 쓰면 크기·시각으로 확인해요. 옮기기는 확인이 끝난 뒤에만 원본을 지워요.
- 오래 걸리면 [창 닫고 계속하기]로 뒤에서 하고, 끝나면 알려 드려요.
- 탭은 색깔로 구분하고, 열어 둔 폴더는 다음에 켜도 그대로예요.

![농구하는 아이들](docs/images/jobs-mascot.png)

[설명서에서 더 보기](assets/help/index.md#복사하고-옮기기)
</details>

### 3. 열지 않고 보기 · F3

사진·문서·코드·PDF를 열지 않고 목록 위에서 바로 봐요.

<details>
<summary>자세히 보기</summary>

- 사진, 동영상 첫 장면, PDF, Office 문서, 코드(색깔 입혀서), Markdown을 보여 줘요.
- 보안(DRM) 문서나 암호 걸린 문서는 오류 대신 쉬운 안내를 보여요.
- 클라우드에만 있는 파일은 누를 때만 내려받아요.

![미리보기](docs/images/preview-image.png)

[설명서에서 더 보기](assets/help/index.md#열지-않고-보기)
</details>

### 4. 공간 늘리기 · 폴더 분석

어떤 폴더가 공간을 차지하는지 큰 상자 그림으로 보여 주고, 지워도 되는 것만 골라 줘요.

<details>
<summary>자세히 보기</summary>

- 임시 파일, 빌드 결과, `node_modules` 같은 다시 만들 수 있는 것만 골라요. 시스템 폴더는 건드리지 않아요.
- 지우는 것은 모두 휴지통으로 가서 되살릴 수 있어요.
- 휴지통이 얼마나 차 있는지도 보고 바로 비울 수 있어요.

![폴더 분석](docs/images/analysis.png)

[설명서에서 더 보기](assets/help/index.md#공간-늘리기)
</details>

### 5. 바탕화면·다운로드 정리

"어디를, 어떻게" 두 가지만 고르면 정리한 모습을 먼저 보여 주고, 누르면 옮겨요. 한 번에 되돌릴 수 있어요.

<details>
<summary>자세히 보기</summary>

- 바탕화면은 "바탕화면 보관" 폴더에 종류별로 모아요.
- 다운로드는 이미 설치한 설치 파일, 중복 파일, 이미 푼 압축 파일을 골라 줘요.
- 몇 GB씩 쌓인 로그는 달마다 zip으로 묶어요.
- 아무것도 지우지 않아요. 같은 파일은 어느 쪽을 남길지 직접 골라요.
- 큰 폴더도 한 번만 읽어서 빨라요. 하다 멈춰도 다음에 [이어서 하기].

![정리](docs/images/organize.png)

[설명서에서 더 보기](assets/help/index.md#바탕화면다운로드-정리)
</details>

### 6. 폴더 틀로 한 번에 만들기 · Ctrl+Shift+T

PARA, Johnny.Decimal, 가족 서류, 프로젝트 단계(PMBOK·IT 개발·건설 설계), 공무원 업무 자료, 유튜브 영상 같은 폴더 구조를 미리 보고 한 번에 만들어요.

<details>
<summary>자세히 보기</summary>

- 폴더마다 무엇을 넣는지 설명이 붙어 있어요.
- 잘 알려진 정리법·표준 19가지와, Foldy가 제안하는 공무원 업무 자료 틀, 유튜브 영상 틀이 있어요.
- 공무원 틀은 업무 하나에 폴더 하나, 그 안을 연도로 나눠요. 담당이 바뀌면 업무 폴더 하나만 넘기면 돼요. 한국 공공기관 기준이고, 인사혁신처가 공개한 폴더 정리 방법을 참고했어요.
- 유튜브 틀은 `날짜_분야_제목` 폴더 하나에 기획부터 올리기까지 모아요. 폴더 정리가 촬영 원본을 옮기지 않게 지켜요.
- 이미 있는 폴더를 이 틀에 맞게 정리할 수도 있어요.

![폴더 틀](docs/images/template-picker.png)

[설명서에서 더 보기](assets/help/index.md#폴더-틀로-한-번에-만들기)
</details>

### 7. 그 밖에

<details>
<summary>실수해도 되살리기 · 메모와 잠금 · 두 폴더 비교</summary>

- **휴지통·이전 버전**: Delete는 휴지통으로. 덮어쓴 파일은 7일 동안 되살릴 수 있어요.
- **잠긴 메모·파일 잠그기·금고**: 암호로 잠가 두어요(AES-256). 파일 이름까지 숨겨요.
- **폴더에 설명 적기**: 폴더 위치 옆 **설명 적기**를 누르면 무엇인지, 어디까지 했는지, 언제까지인지만 물어요. **더 적기**에는 하는 일(회사원·디자이너·공무원·컨설턴트 등)에 맞는 칸이 있어요. 상태·마감일·태그가 폴더 목록에 보이고, 모아 보거나 엑셀용 표로 복사해요.
- **인수인계용 폴더 목차**: 폴더에 번호를 붙이고 적어 둔 설명을 옆에 적은 표를 만들어요. 문서에 붙여 넣거나 한글(HWPX)·워드·엑셀·텍스트·마크다운 파일로 저장해요.
- **압축하기**: 암호, 나누기, 저장할 곳을 차례로 물어요. 이 컴퓨터에 맞는 병렬 처리 수를 한 번 재 두고(지금 할지 다음에 할지 먼저 물어요) 빠르게 압축해요.
- **압축 풀기**: zip, 7z, rar, alz, egg, tar와 암호가 걸린 것, 나눈 것을 풀어요. 있던 파일은 덮어쓰지 않아요.
- **두 폴더 비교하고 맞추기**: 양쪽 창을 비교해서 다른 것만 보여 주고, 맞출 수 있어요.
- **누가 이 파일을 쓰고 있나요?**: 복사·삭제가 안 되면 붙잡고 있는 프로그램 이름을 알려 줘요.

</details>

<details>
<summary>AI와 연결하기 (선택)</summary>

Claude, Codex, Gemini, Cursor, VS Code, Antigravity를 단추 하나로 연결해요. AI가 Foldy로 파일을 찾고 폴더 크기를 볼 수 있어요. **읽기만** 하고, 내 계정이 볼 수 있는 것만 보며, 기본은 꺼져 있어요. Foldy의 다른 기능은 모두 AI 없이, 인터넷 없이 돼요.

[설명서에서 더 보기](assets/help/index.md#ai와-연결하기)
</details>

<details>
<summary>회사 드라이브·느린 드라이브</summary>

- 폴더를 열 때마다 속도를 재서 느린 드라이브를 스스로 알아채요. 목록부터 보여 주고 무거운 일은 뒤로 미뤄요.
- 회사 보안 드라이브처럼 느린 곳도 몇 개를 같이 읽는 게 가장 빠른지 직접 재 보고 골라요.
- 끄거나 업데이트해도 하던 곳부터 이어서 준비해요.
- 외장하드는 디스크 고유번호로 구분해서, 다른 디스크를 같은 글자로 꽂아도 섞이지 않아요.

[설명서에서 더 보기](assets/help/index.md#회사-드라이브느린-드라이브)
</details>

<details>
<summary>개발자 기능 · Git, SFTP, 터미널</summary>

- **Git**: 프로젝트 폴더에 들어가면 브랜치·변경 수가 보이고, 단추로 커밋·가져오기·올리기. 변경 내용·기록·Blame도 봐요.
- **SFTP**: 서버 폴더를 탭으로 열고 끌어 놓기로 올리고 내려받아요.
- **터미널**: 지금 폴더에서 바로 열어요.

[설명서에서 더 보기](assets/help/index.md#개발자-기능)
</details>

## 설치

[최신 버전](https://github.com/chadolkr/Foldy/releases/latest)에서 `Foldy-<버전>-x64.msi`를 받아 더블클릭해요. 업데이트는 저절로 돼요. [Microsoft Store(Foldy Desktop)](https://apps.microsoft.com/detail/XP8M2DSPH17Z14)에서 받아도 같은 서명된 MSI가 깔려요.

> **공식 주소는 https://github.com/chadolkr/Foldy 와 https://chadolkr.github.io/Foldy/ 두 곳과 [Microsoft Store의 Foldy Desktop](https://apps.microsoft.com/detail/XP8M2DSPH17Z14)뿐이에요.** 받은 파일이 진짜인지 확인하는 방법(SHA-256, 빌드 출처 증명)과 Foldy가 인터넷에 연결하는 경우는 [SECURITY.md](SECURITY.md)에 있어요.

<details>
<summary>자세히 보기</summary>

- **모든 사용자용 설치(기본)**: 빠른 찾기를 위한 서비스(FoldyIndexer)가 함께 설치되고, 제거할 때 함께 지워져요. 서비스는 PC 전체를 준비하지만, 찾기 결과에는 찾는 사람의 폴더와 공용 폴더만 나와요.
- **나만 설치**: 관리자 권한 없이 설치해요. 서비스 없이도 모든 드라이브를 찾아요.
- 설치 파일은 코드 서명돼 있어요(게시자 CHA SEONG HYUN). 새 인증서라 Windows가 "PC 보호" 창을 띄우면 게시자를 확인하고 **추가 정보 → 실행**을 눌러요.
- 업데이트는 서명과 해시를 확인한 뒤에만 설치하고, 복사·이동 중이면 끝날 때까지 기다려요.
- 인터넷이 없는 PC는 MSI를 USB로 옮겨 설치하면 돼요.
- 제거: Windows 설정 → 앱 → 설치된 앱 → Foldy → 제거.

</details>

## 더 알고 싶다면

- 📖 [사용 설명서](assets/help/index.md): 앱에서 **F1**로도 열려요. 5개 언어.
- 🛠️ [기술 자료](docs/TECHNICAL.md): 구성도와 빠르게 찾기 위한 숨은 방법들(MFT·변경 기록, 느린 드라이브 살살 모으기, 복사 엔진).
- 🎨 [디자인 원칙](docs/DESIGN-PRINCIPLES.md): 할아버지 할머니도 설명서 없이 쓸 수 있게.
- 🔒 [보안](SECURITY.md) · [개인정보](PRIVACY.md)
- 📝 [바뀐 점](CHANGELOG.md) · [결정 기록](docs/DECISIONS.md)

## 소스에서 빌드

필요한 도구: .NET 10 SDK, Rust stable (MSVC), Visual Studio C++ Build Tools.

```powershell
./build.ps1            # Rust → .NET 빌드 + 전체 테스트
```

실행: `src/Foldy.App/bin/Release/net10.0-windows/Foldy.exe`. 폴더 구성은 [기술 자료](docs/TECHNICAL.md#구성-요소)에 있어요.

## 기여하기

누구나 함께할 수 있어요.

- **의견**: 앱 왼쪽 메뉴 맨 아래의 **맹글어줘**로 가입 없이 보낼 수 있어요. 어떻게 됐는지도 같은 창에서 볼 수 있어요.
- **버그**: [이슈](https://github.com/chadolkr/Foldy/issues)에 남겨 주세요. 앱의 도움말 → 버그 신고를 쓰면 버전과 기록이 저절로 채워져요.
- **코드**: 포크해서 고친 뒤 PR을 보내 주세요. 보내기 전에 `./build.ps1`이 통과하는지 확인해 주세요. AI로 만든 코드도 괜찮아요. PR에 밝혀 주세요([CONTRIBUTING.md](CONTRIBUTING.md)).
- **원칙**: 복잡한 기능보다 단순하고 안정적인 쪽을 골라요. [디자인 원칙](docs/DESIGN-PRINCIPLES.md)을 먼저 읽어 주세요.
- **주의**: 회사·개인 정보는 코드·이슈·화면 캡처에 넣지 말아 주세요. 기여한 코드는 GPL-3.0-or-later로 배포돼요.

## Code signing policy

1.20.3부터 GitHub Releases의 실행 파일(`Foldy.exe`, `Foldy.*.dll`, `foldy-*.exe`)과 MSI, 1.35.1 다음 버전부터는 함께 넣는 공개 라이브러리 파일까지 **Certum 오픈소스 코드 서명 인증서**(게시자 CHA SEONG HYUN)로 Authenticode 서명합니다 ([docs/certum-signing.md](docs/certum-signing.md)). 새 인증서라 평판이 쌓이기 전에는 Windows가 "PC 보호" 창을 띄울 수 있어요.
[Microsoft Store 판(Foldy Desktop)](https://apps.microsoft.com/detail/XP8M2DSPH17Z14)은 이 서명된 MSI를 그대로 설치합니다 ([docs/store.md](docs/store.md)).

서명되는 파일은 이 저장소의 소스에서 GitHub Actions([release.yml](.github/workflows/release.yml))로만 빌드하고, 서명 키는 Certum 클라우드에만 있습니다. 서명 단계는 태그 릴리스(Environment `release`)에서만 돕니다.
업데이트 정보(`update.json`)는 지금도 Ed25519로 서명됩니다 ([docs/release-signing.md](docs/release-signing.md)).

Team roles / 역할:

- Committers and reviewers / 커미터·리뷰어: [CHA SEONG HYUN](https://github.com/chadolkr)
- Approvers / 승인자: [CHA SEONG HYUN](https://github.com/chadolkr)

Privacy policy / 개인정보 정책: [PRIVACY.md](PRIVACY.md). 이 프로그램은 사용자가 켜거나 직접 실행한 기능(업데이트 확인, 동의한 오류 보고, 직접 보낸 의견, SFTP·Git 연결 등)을 빼고는 어떤 정보도 다른 네트워크 시스템으로 보내지 않습니다.
This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## 왜 오픈소스인가요

> 저는 오픈소스 덕분에 여기까지 올 수 있었습니다. Foldy는 그 고마움을 갚는 저의 작은 방법입니다. 누구나 차별 없이, 행복해지기를 바랍니다.
>
> — CHA SEONG HYUN

그래서 Foldy는 GPL-3.0으로 공개합니다.
쓰다가 불편한 점이나 아이디어가 있으면 언제든 앱의 **맹글어줘**나 메일([foldyfilemanager@gmail.com](mailto:foldyfilemanager@gmail.com)), [이슈](https://github.com/chadolkr/Foldy/issues)와 PR로 함께해 주세요.

## 라이선스

[GPL-3.0-or-later](LICENSE) · [오픈소스 고지](THIRD-PARTY-NOTICES.md) · 개발자 CHA SEONG HYUN · <https://github.com/chadolkr/Foldy>
