# 사용자 의견 받고 정하기

앱 메인 화면 왼쪽 아래의 **맹글어줘**로 들어온 의견은 비공개 저장소(`IDEAS_REPO`)의 이슈가 된다. 라벨은 `의견`과 `새 기능` 또는 `기능 개선`.
**개발자가 정한 것만 만들어 배포한다.**

## 정하는 방법 (휴대폰 GitHub 앱으로 충분하다)

| 이슈에 하는 일 | 보낸 사람의 Foldy에 보이는 것 |
|---|---|
| 그대로 둔다 | 👀 검토 중이에요 |
| 라벨 `반영하기로 함`을 붙인다 | 🛠 반영하기로 했어요 |
| **Close as completed**로 닫는다 | ✓ 반영됐어요. 마일스톤 이름이 `1.34.0` 같은 버전이면 버전도 보이고, 그 버전을 쓰게 될 때 알린다 |
| **Close as not planned**로 닫는다 | 이번에는 어려워요 |
| **답:** 으로 시작하는 댓글을 쓴다 | 만든 사람의 답 (맨 마지막 것 하나) |
| `Duplicate of #12`라고 댓글을 쓴다 | 12번 의견의 상태를 따라간다 |

- 다른 댓글, 이슈 번호, 제목, 주소는 앱에 보이지 않는다.
- 배포하기 전에 닫지 않는다. 마일스톤 없이 닫으면 "반영됐어요"가 바로 나간다.
- 상태는 Foldy를 켠 뒤 1분, 그 뒤 12시간마다, 그리고 의견 창을 열 때 새로 읽는다.

## 서버 (tools/crash-relay/src/ideas.ts)

- `POST /v1/ideas`: `{ schema: 1, id, kind: "new"|"improve", text, appVersion, language }`. 글은 4,000자까지. 같은 `id`는 한 번만 만든다. 하루 200개까지(`MAX_NEW_IDEAS_PER_DAY`).
- `POST /v1/ideas/status`: `{ ids: [...] }` 50개까지 → `{ ideas: [{ id, state, version?, reply? }] }`. 모르는 번호는 뺀다.
- IP당 1분에 30건. 회사처럼 여러 사람이 한 주소를 쓰는 곳이 있어 오류 신고(5건)와 따로 센다.
- 토큰은 서버의 비밀 값(`GITHUB_TOKEN`)에만 있고, 두 저장소의 Issues 권한만 준다.

## 앱 (src/Foldy.Reporting/IdeaBox.cs, src/Foldy.App/IdeaWindow.xaml)

- 쓴 의견은 먼저 `%LOCALAPPDATA%\Foldy\ideas.json`에 저장하고 보낸다. 못 보내면 10분마다 다시 보낸다.
- 화면의 메일 주소는 `Foldy.Reporting.csproj`의 `FoldyContactEmail`(foldyfilemanager@gmail.com)이다. 모두에게 보이는 주소이므로 개인 메일은 넣지 않는다.
- 메일로 온 의견은 상태를 돌려줄 수 없다. 비공개 저장소에 이슈로 옮겨 함께 검토하고, 결과는 메일로 답한다.
- 시험은 `FOLDY_TEST_IDEAS_URL`에 이 PC 안의 주소를 준다. 진짜 서버로는 보내지 않는다.
