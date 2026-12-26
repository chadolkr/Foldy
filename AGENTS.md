# AI 코딩 도구용 안내 (AGENTS.md)

Claude Code, Codex, Copilot 같은 AI 도구로 Foldy를 고칠 때 먼저 읽는 짧은 안내예요. 사람 기여자도 같은 규칙을 따라요([CONTRIBUTING.md](CONTRIBUTING.md)).

## 프로젝트

- Windows용 파일 관리자. UI는 C# .NET 10 + WPF(`src/`), 색인·복사 엔진은 Rust(`engine/`). 찾기 색인은 메모리와 전용 파일(`.idx`), 폴더 분석 결과와 정리 계획 저장은 SQLite.
- 테스트는 `tests/`(.NET)와 각 crate 안(Rust). 화면 자동 테스트는 `tests/Foldy.UiTests`(FlaUI).
- 화면 문구는 5개 언어(ko·en·es·ja·zh-CN). 번역 원본은 `build/i18n/`.

## 빌드와 테스트

- `./build.ps1` 하나로 Rust 빌드, 테스트, clippy, .NET 빌드와 테스트를 모두 돌려요. CI도 같은 스크립트를 써요.
- 끝났다고 말하기 전에 빌드와 테스트가 통과하는지 확인해 주세요. 테스트를 건너뛰거나 끄지 마세요.

## 꼭 지킬 것

1. **디자인 원칙**: 화면이나 기능을 바꾸면 [docs/DESIGN-PRINCIPLES.md](docs/DESIGN-PRINCIPLES.md)를 따라요. 처음 보는 사람도 바로 쓸 수 있게, 쉬운 말(해요체)로, 되돌릴 수 있게.
2. **회사·개인 정보 금지**: 코드·커밋·문서·화면 캡처에 회사 이름, 사내 주소, 사용자 이름이 든 경로, 이메일을 넣지 않아요([docs/no-company-info.md](docs/no-company-info.md)).
3. **비밀 금지**: 서명 키, 토큰, 비밀번호를 커밋하지 않아요.
4. **결정은 기록**: 설계를 정하거나 바꾸면 [docs/DECISIONS.md](docs/DECISIONS.md)에 이유와 함께 적어요.
5. **버전**: [유의적 버전](docs/versioning.md)을 따라요.
6. **라이선스**: GPL-3.0-or-later. 새 의존 패키지는 GPL-3.0과 호환되는 것만.
7. **소개 페이지와 Store 글은 함께**: 소개 페이지(`site/src/i18n/*.ts`)의 기능·약속 설명을 바꾸면 Microsoft Store 글([docs/store-listing/](docs/store-listing/), 5개 언어)도 같은 PR에서 맞춰요. 반대도 같아요. Store 판(Foldy Desktop)은 설치판과 같은 서명된 MSI라 기능이 같아요. 릴리스 때 "새로운 기능"(셋째 칸)은 자동으로 올라가고, 나머지 칸은 사람이 Partner Center에서 고쳐요([docs/store.md](docs/store.md)).
8. **문서는 늘 지금 버전에 맞게**: 기능을 더하거나 바꾸면(화면, 단추, 단축키 포함) 같은 PR에서 **소개 페이지와 설명서를 5개 언어 모두** 고쳐요. 한 언어라도 빠지면 병합하지 않고, 문서를 나중으로 미루고 배포하지 않아요.
   - 고칠 곳: 소개 페이지(`site/src/i18n/*.ts`, 5개 언어), 앱과 함께 배포되는 설명서(`assets/help/index*.md`, 5개 언어), Store 글(`docs/store-listing/`, 5개 언어), README(한국어·영어), [CHANGELOG.md](CHANGELOG.md), 그리고 화면이 달라졌으면 그림(`docs/images/`, `assets/help/images/`).
   - **새 기능에는 New를 붙여요** (2026-12-27 사용자): 왼쪽 메뉴 맨 위 New를 누르면 그 기능의 쓰는 법과 쓸 데가 나오고, 기능이 실제로 있는 자리에도 New 배지를 붙여요. 오른쪽 클릭 메뉴에만 두면 아무도 못 찾아요. 소개를 열면, 기능을 쓰면, 또는 2주가 지나면 저절로 사라져요(`NewFeature`). 새 기능을 내는 판마다 `NewWindow.xaml`과 `new.*` 글, `NewWindow.Feature`, `ShellWindow.ShowNew`의 자리를 그 기능으로 바꿔요.
   - 새 설명만 더하지 말고, 없어지거나 옮긴 단추·단축키·이름을 저장소에서 찾아 옛 설명도 고쳐요.
   - 버전 번호를 올리면 `DocsMatchVersionTests`가 CHANGELOG, Store 글, 소개 페이지에 그 버전이 있는지 확인해요. 내용이 맞는지는 사람이 봐요.

## 보안 문제

취약점을 찾으면 공개 이슈나 PR에 자세히 쓰지 말고, 고친 뒤에 공개해요. 지난 리뷰는 [docs/reviews/](docs/reviews/)에 있어요.

## AI 사용 밝히기

AI 도구의 도움을 받았으면 PR 설명에 적어 주세요. 커밋에는 `Assisted-by: 도구 이름` 한 줄을 붙여도 좋아요. 올리는 사람이 내용을 직접 확인하고 책임져요.
