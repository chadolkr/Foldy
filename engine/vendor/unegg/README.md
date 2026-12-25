# unegg 0.3.0 (고친 사본)

원본: https://github.com/alkegi/unegg, crates.io의 0.3.0, MIT(`LICENSE`). 명령줄 프로그램(`main.rs`)은 뺐다.

진짜 알집(12.38)이 만든 egg로 시험하다 찾은 것 두 가지(1, 2)를 고쳤다. 고친 줄에는 `Foldy:`라고 적었다.

1. `src/decompress/lzma.rs`: 알집의 LZMA 조각에는 끝 표시가 없다. 원래 크기를 알려 주지 않으면 lzma-rs가 입력을 다 읽자마자 멈춰, 마지막 0x00 한 바이트가 빠지고 망가진 파일로 보는 일이 있다(진짜 알집 파일의 조각 2,535개 가운데 24개). 조각에 적힌 크기를 넘긴다.
2. `src/archive.rs`: 알집은 Windows 날짜를 세계 시각이 아니라 현지 시각으로 적는다. 세계 시각인 POSIX 날짜와 가릴 수 있게 `EggFileEntry::utc_time`을 더했다.
3. `src/aes_ctr.rs`: 동작은 같다. 계산한 키를 0으로 채운 버퍼 대신 바로 받는다(CodeQL이 고정된 키로 잘못 본다).

원본의 새 판에 1, 2가 고쳐지면 이 폴더와 `engine/Cargo.toml`의 `[patch.crates-io]`를 지운다.
