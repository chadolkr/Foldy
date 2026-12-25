# Third-party notices / 오픈소스 고지

Foldy는 아래 오픈소스 구성 요소를 사용합니다. 각 구성 요소에는 해당 라이선스가 적용됩니다.
Foldy uses the following open-source components, each under its own license.

## .NET (NuGet)

| 구성 요소 | 라이선스 |
| --- | --- |
| .NET runtime, WPF, Microsoft.Extensions.*, Microsoft.Data.Sqlite, System.ServiceProcess.ServiceController | MIT |
| CommunityToolkit.Mvvm | MIT |
| Serilog, Serilog.Sinks.File, Serilog.Extensions.Hosting | Apache-2.0 |
| Markdig | BSD-2-Clause |
| SharpZipLib | MIT |
| SSH.NET | MIT |
| QRCoder | MIT |
| SQLitePCLRaw, SQLite | Apache-2.0 / Public Domain |

## Rust (crates.io)

| 구성 요소 | 라이선스 |
| --- | --- |
| tokio, tokio-macros, mio, bytes, rusqlite, libsqlite3-sys, generic-array, zmij, rarchive, unalz, unegg, libazo, lzma-rs, deflate64, simd-adler32 | MIT |
| serde, serde_json, postcard, rayon, crossbeam-*, thiserror, windows, windows-sys, windows-service, windows-*, sha2, digest, ed25519, signature, zeroize, hashbrown, hashlink, smallvec, socket2, itoa, getrandom, cfg-if, bitflags, either, widestring, typenum, cobs, pin-project-lite, fallible-iterator, fallible-streaming-iterator, cpufeatures, block-buffer, crypto-common, syn, quote, proc-macro2, unicode-ident, aes, cipher, inout, hmac, pbkdf2, sha1, hybrid-array, ctutils, cmov, const-oid, cpubits, core_detect, crc, crc-catalog, crc32fast, flate2, bzip2, chrono, num-traits, scopeguard, simdutf8, multiversion_no_op | MIT OR Apache-2.0 |
| ed25519-dalek, curve25519-dalek, subtle, zstd, zstd-safe, zstd-sys (Zstandard) | BSD-3-Clause |
| encoding_rs | (Apache-2.0 OR MIT) AND BSD-3-Clause |
| lzma-rust2, rpassword, rtoolbox | Apache-2.0 |
| libbz2-rs-sys | bzip2-1.0.6 |
| adler2 | 0BSD OR MIT OR Apache-2.0 |
| miniz_oxide | MIT OR Zlib OR Apache-2.0 |
| ppmd-rust | CC0-1.0 OR MIT-0 |
| foldhash, zlib-rs | Zlib |
| memchr, byteorder | Unlicense OR MIT |

unegg는 두 곳을 고친 사본을 넣었어요. 고친 내용과 라이선스 전문은 `engine/vendor/unegg`에 있어요.

## 글꼴·도구 / Fonts and tools

| 구성 요소 | 라이선스 |
| --- | --- |
| Pretendard | SIL Open Font License 1.1 (`assets/fonts/Pretendard-OFL-1.1.txt`) |
| WiX Toolset (설치 파일 생성) | MS-RL |
| 7-Zip 26.02 `7za.exe` (암호를 건 압축과 압축 풀기, 고치지 않음 / password-protected archives and extracting, unmodified), Copyright (C) Igor Pavlov, [소스 / source](https://github.com/ip7z/7zip) | LGPL-2.1-or-later, 일부 BSD (`tools/7zip/License.txt`) |

## 설명서 그림의 로고 / Logos in the user guide

사용 설명서의 "여러 도구를 Foldy 하나로" 그림에만 쓴다. 그 프로그램은 Foldy에 들어 있지 않다. 이름과 로고는 각 주인의 것이며, Foldy와 관계가 없다.
Used only in one user-guide picture. The programs themselves are not included. Names and logos belong to their owners, who are not affiliated with Foldy.

| 로고 | 만든 사람 | 라이선스 |
| --- | --- | --- |
| Git | Jason Long | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) |
| WinDirStat | WinDirStat Team | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) |
| Double Commander | Андрей Гудяк (Andryei Gudyak) | GPL-2.0-or-later |
| QuickLook | QL-Win Contributors | GPL-3.0-or-later |
| dupeGuru | Jérôme Cantin | GPL-3.0 |
| WinMerge | WinMerge 개발팀 | GPL-2.0-or-later |
| Flow Launcher | Flow-Launcher | MIT |

가져온 곳은 `build/help-images/README.md`.

라이선스 전문은 각 프로젝트의 저장소와 패키지에 들어 있습니다. MIT·BSD·Apache-2.0 전문 사본이 필요하면
https://opensource.org/licenses 에서 볼 수 있습니다.
