# 설명서 그림 만들기

`one-app.mjs`는 사용 설명서의 "여러 도구를 Foldy 하나로" 그림(`assets/help/images/**/one-app.png`)을 5개 언어로 만든다.

```
node build/help-images/one-app.mjs            # playwright가 있어야 한다
CJK_FONT_CSS=<Noto Sans JP/SC css> node ...   # 일본어·중국어 글꼴이 없는 PC에서
```

글과 도구 목록은 `one-app.json`. 도구를 더할 때는 **Foldy에 실제로 있는 기능**과 짝이 되는지, **로고를 써도 되는지** 먼저 확인한다.

## 로고 (`logos/`)

실제 로고는 로고나 그 저장소 전체가 GPL-3.0에서 쓸 수 있는 자유 라이선스인 것만 쓴다. 모양은 바꾸지 않고 크기만 줄인다(WinMerge는 둘레의 빈칸만 잘랐다).

| 파일 | 도구 | 만든 사람 · 라이선스 | 가져온 곳 (2026-12-23) |
| --- | --- | --- | --- |
| `git.svg` | Git | Jason Long · CC BY 3.0 | git-scm.com/community/logos |
| `windirstat.png` | WinDirStat | WinDirStat Team · CC BY 3.0 | windirstat/windirstat `windirstat/logos/logo_256px.png` |
| `doublecmd.svg` | Double Commander | Андрей Гудяк (Andryei Gudyak) · GPL-2.0-or-later | doublecmd/doublecmd `pixmaps/mainicon/dc_256.svg` |
| `quicklook.png` | QuickLook | QL-Win Contributors · GPL-3.0-or-later | QL-Win/QuickLook `Build/Assets/Square44x44Logo.altform-unplated_targetsize-256.png` |
| `dupeguru.png` | dupeGuru | Jérôme Cantin · GPL-3.0 | arsenetar/dupeguru `images/dgse_logo_128.png` |
| `winmerge.png` | WinMerge | WinMerge 개발팀 · GPL-2.0-or-later | WinMerge/winmerge `Src/res/LogoImages/WinMergeLogo.png` |
| `flowlauncher.png` | Flow Launcher | Flow-Launcher · MIT | Flow-Launcher/Flow.Launcher `Artworks/Logo/logo256.png` |

로고 대신 직접 그린 기능 그림과 이름만 쓰는 것:

| 도구 | 까닭 |
| --- | --- |
| Everything | 로고를 써도 된다는 글을 찾지 못함 |
| WinSCP | 그림은 GPL이 아니며 다시 쓰지 못한다고 라이선스에 적혀 있음 (license.txt B) |
| VeraCrypt | 라이선스가 이름·로고 권리를 주지 않음 (License.txt) |

같은 까닭으로 넣지 않은 것: FileZilla(상표 정책이 로고를 허락 없이 못 쓰게 함), PowerToys(Microsoft 로고는 따로 허락이 있어야 함).
