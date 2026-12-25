# 7-Zip (7za.exe)

Foldy의 압축하기에서 **암호를 건 압축 파일(.7z)**을 만들 때만 쓰는 명령줄 프로그램이에요. 고치지 않고 그대로 넣었어요.

- 버전: 26.02 (x64), 저작권 Igor Pavlov, 라이선스 GNU LGPL + 일부 BSD ([License.txt](License.txt))
- 받은 곳: https://github.com/ip7z/7zip/releases/download/26.02/7z2602-extra.7z (SHA-256 `081df9e9311dfd9c9e0e98c1c80180b99bb51e4cb24156b5f3057fe3c259d70a`)의 `x64/7za.exe`
- 7za.exe SHA-256: `35d4d69d7cd6cb44558f208c3b1334268013f9daf82d2dda848893a1c30c59c2`
- 소스 코드: https://github.com/ip7z/7zip (태그 26.02), https://www.7-zip.org

새 버전으로 바꿀 때는 위 파일에서 `x64/7za.exe`와 `License.txt`를 꺼내 바꾸고, 이 문서와 `tests/Foldy.Core.Tests/CompressTests.cs`의 해시를 함께 고쳐요.
