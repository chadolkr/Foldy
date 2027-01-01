# 7-Zip (7za.exe)

Foldy의 압축하기에서 **암호를 건 압축 파일(.7z)**을 만들 때만 쓰는 명령줄 프로그램이에요. 고치지 않고 그대로 넣었어요.

- 버전: 26.07 (x64), 저작권 Igor Pavlov, 라이선스 GNU LGPL + 일부 BSD ([License.txt](License.txt))
- 받은 곳: https://github.com/ip7z/7zip/releases/download/26.07/7z2607-extra.7z (SHA-256 `085ccc68e773f0ab98de0cd67460f1cc942c43302182e1c03f2b909de7886f4b`)의 `x64/7za.exe`
- 7za.exe SHA-256: `b23235958aa072e60e5d380c0f5bd695541dd9f22b822f7b4d33d4b290ba19cd`
- 소스 코드: https://github.com/ip7z/7zip (태그 26.07), https://www.7-zip.org

새 버전으로 바꿀 때는 위 파일에서 `x64/7za.exe`와 `License.txt`를 꺼내 바꾸고, 이 문서와 `tests/Foldy.Core.Tests/CompressTests.cs`의 해시를 함께 고쳐요.
