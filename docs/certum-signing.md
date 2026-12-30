# Certum 코드 서명 (2026-12-01부터)

Foldy의 exe·dll·MSI는 **Certum 오픈소스 코드 서명 인증서**(SimplySign 클라우드, 이름 CHA SEONG HYUN)로 서명한다.
키는 Certum 클라우드에만 있고, 서명할 때 SimplySign Desktop이 일회용 코드(TOTP)로 로그인해 가상 카드처럼 붙는다.

## CI (release.yml)

1. `Certum SimplySign login` — `dismine/windows-app-signing-setup-action`(SHA 고정)이 SimplySign Desktop을 설치하고 자동 로그인
2. `Certum sign payload` — `dist/Foldy-Setup/payload`의 exe·dll 가운데 서명이 없는 것을 모두 서명(함께 넣는 공개 라이브러리 포함, 이미 서명된 .NET 파일은 건너뜀), setup zip 다시 만들기
3. MSI·MSIX를 서명된 payload로 만든다
4. `Certum sign MSI` — 두 MSI(모든 사용자·나만 설치) 서명, 그 뒤 update.json 해시 계산

서명 스크립트: `build/sign/certum-sign.ps1` (SHA-256, 타임스탬프 http://time.certum.pl, 서명 뒤 지문까지 확인).

## 필요한 값 (GitHub → Settings → Environments → `release` → secrets)

| 이름 | 내용 |
|---|---|
| `CERTUM_USERNAME` | SimplySign 로그인 아이디(Certum 계정 이메일) |
| `CERTUM_OTP_URI` | SimplySign 앱 등록 QR 안의 `otpauth://totp/...` 주소 |
| `CERTUM_KEY_ID` | 인증서 SHA1 지문 40자 (비밀은 아님, 변수로 둬도 됨) |

세 값이 모두 있어야 서명 단계가 돈다. 하나라도 없으면 지금처럼 서명 없이 릴리스된다.
`CERTUM_OTP_URI`는 휴대폰 앱과 같은 비밀이라 채팅·저장소·문서 어디에도 적지 않는다.

## 노트북에서 직접 서명

SimplySign Desktop 로그인 뒤:
`./build/sign/certum-sign.ps1 -Thumbprint <지문> -Path <파일들>`
