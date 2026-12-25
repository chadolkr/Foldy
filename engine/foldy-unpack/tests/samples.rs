//! 진짜 압축 파일을 끝까지 풀어 견준다. rar는 RARLAB의 rar 5.5·7.0이, alz·egg는 `samples/make.py`가 만들었다.

use std::collections::BTreeMap;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicU32, Ordering};
use std::time::{Duration, SystemTime};

use chrono::TimeZone;
use foldy_unpack::{Fail, Progress, extract, list};

/// 암호를 건 시험 파일의 암호.
fn password() -> String {
    std::fs::read_to_string(sample("password.txt")).unwrap()
}

fn sample(name: &str) -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR"))
        .join("tests/samples")
        .join(name)
}

struct Temp(PathBuf);

impl Temp {
    fn new() -> Self {
        static N: AtomicU32 = AtomicU32::new(0);
        let p = std::env::temp_dir().join(format!(
            "foldy-unpack-{}-{}",
            std::process::id(),
            N.fetch_add(1, Ordering::Relaxed)
        ));
        std::fs::create_dir_all(&p).unwrap();
        Temp(p)
    }
}

impl Drop for Temp {
    fn drop(&mut self) {
        let _ = std::fs::remove_dir_all(&self.0);
    }
}

fn files(dir: &Path) -> BTreeMap<String, Vec<u8>> {
    fn walk(root: &Path, dir: &Path, out: &mut BTreeMap<String, Vec<u8>>) {
        for e in std::fs::read_dir(dir).unwrap().map(Result::unwrap) {
            let p = e.path();
            if e.file_type().unwrap().is_dir() {
                walk(root, &p, out);
            } else {
                let name = p
                    .strip_prefix(root)
                    .unwrap()
                    .to_string_lossy()
                    .replace('\\', "/");
                assert!(
                    e.file_type().unwrap().is_file(),
                    "링크는 풀지 않는다: {name}"
                );
                out.insert(name, std::fs::read(&p).unwrap());
            }
        }
    }
    let mut out = BTreeMap::new();
    walk(dir, dir, &mut out);
    out
}

fn expected() -> BTreeMap<String, Vec<u8>> {
    let big: String = (0..3000)
        .map(|i| format!("{i}번째 줄: 압축 풀기 시험입니다.\n"))
        .collect();
    let mut exe = b"MZ".to_vec();
    (0..8).for_each(|_| exe.extend(0..=255u8));
    [
        ("자료/보고서.txt", "내용입니다".as_bytes().to_vec()),
        ("자료/큰 글.txt", big.into_bytes()),
        ("자료/빈 파일.txt", vec![]),
        ("자료/하위/실행.exe", exe),
    ]
    .into_iter()
    .map(|(n, b)| (n.to_string(), b))
    .collect()
}

fn unpacked(
    archive: &Path,
    password: Option<&str>,
    threads: usize,
) -> Result<BTreeMap<String, Vec<u8>>, Fail> {
    let t = Temp::new();
    extract(archive, &t.0, password, threads, &Progress::default())?;
    Ok(files(&t.0))
}

#[test]
fn every_kind_unpacks_to_the_same_files() {
    for name in [
        "rar4.rar",
        "rar5.rar",
        "rar4-ppmd.rar",
        "rar5-ppmd.rar",
        "plain.alz",
        "deflate.egg",
        "bzip2.egg",
        "solid.egg",
    ] {
        for threads in [1, 4] {
            assert_eq!(
                unpacked(&sample(name), None, threads).unwrap_or_else(|e| panic!("{name}: {e:?}")),
                expected(),
                "{name}"
            );
        }
        let l = list(&sample(name), None).unwrap();
        assert!(!l.encrypted, "{name}");
        let sizes: u64 = l.items.iter().filter(|i| !i.link).map(|i| i.size).sum();
        assert_eq!(
            sizes,
            expected().values().map(|b| b.len() as u64).sum::<u64>(),
            "{name}"
        );
    }
}

#[test]
fn passwords_are_checked() {
    for name in [
        "rar4-password.rar",
        "rar5-password.rar",
        "rar4-solid-names.rar",
        "rar5-solid-names.rar",
        "password.alz",
        "password.egg",
        "aes.egg",
    ] {
        assert_eq!(
            unpacked(&sample(name), Some(&password()), 4)
                .unwrap_or_else(|e| panic!("{name}: {e:?}")),
            expected(),
            "{name}"
        );
        for wrong in [None, Some("틀린 암호"), Some("wrong")] {
            let e = unpacked(&sample(name), wrong, 1).unwrap_err();
            assert!(matches!(e, Fail::Password), "{name} {wrong:?}: {e:?}");
        }
        match list(&sample(name), None) {
            Ok(l) => assert!(l.encrypted, "{name}"),
            Err(e) => assert!(matches!(e, Fail::Password), "{name}: {e:?}"), // 이름까지 가렸다
        }
    }
}

#[test]
fn split_rar_opens_from_the_first_part_and_a_missing_part_is_told() {
    let mut want = expected();
    want.remove("자료/큰 글.txt");
    for v in ["rar4", "rar5"] {
        let first = sample(&format!("{v}-parts.part1.rar"));
        assert_eq!(unpacked(&first, None, 2).unwrap(), want);
        let t = Temp::new();
        let alone = t.0.join("a.part1.rar");
        std::fs::copy(first, &alone).unwrap();
        assert!(matches!(list(&alone, None), Err(Fail::Broken(_))));
    }
}

#[test]
fn damaged_files_are_told_and_never_panic() {
    for name in [
        "rar4.rar",
        "rar5.rar",
        "plain.alz",
        "deflate.egg",
        "solid.egg",
    ] {
        let whole = std::fs::read(sample(name)).unwrap();
        let t = Temp::new();
        let p = t.0.join("damaged");
        for keep in [3, 5, 40, whole.len() / 2, whole.len() - 60] {
            std::fs::write(&p, &whole[..keep]).unwrap();
            assert!(unpacked(&p, None, 2).is_err(), "{name}: {keep}바이트만");
        }
        let mut lucky = 0;
        for at in (8..whole.len()).step_by(whole.len() / 60) {
            let mut b = whole.clone();
            b[at] ^= 0x55;
            std::fs::write(&p, b).unwrap();
            lucky += u32::from(unpacked(&p, None, 2).is_ok()); // 날짜처럼 내용과 상관없는 자리일 수 있다
        }
        assert!(lucky < 12, "{name}: 망가진 것을 {lucky}번 지나쳤다");
    }
}

#[test]
fn nothing_is_written_outside_the_folder() {
    let t = Temp::new();
    let to = t.0.join("a/b");
    std::fs::create_dir_all(&to).unwrap();
    extract(&sample("escape.alz"), &to, None, 1, &Progress::default()).unwrap();
    assert_eq!(
        files(&t.0).into_keys().collect::<Vec<_>>(),
        ["a/b/C_/a.txt"]
    );
}

/// 알집의 "압축률 가장 높게": LZMA 조각에 끝 표시가 없어, 크기를 모르고 풀면
/// 마지막 0x00 한 바이트를 빠뜨리고 멈추는 일이 있다.
#[test]
fn lzma_blocks_without_an_end_marker_unpack() {
    for threads in [1, 4] {
        let mut got = unpacked(&sample("lzma.egg"), None, threads).unwrap();
        // 한 바이트가 모자라던 내용. 바이트가 맞는지는 푸는 쪽이 CRC로 본다
        for (name, size) in [("자료/조각/294.txt", 640), ("자료/조각/846.txt", 256)] {
            assert_eq!(got.remove(name).map(|b| b.len()), Some(size), "{name}");
        }
        assert_eq!(got, expected());
    }
}

#[test]
fn dates_are_kept() {
    // 2025-12-25 12:30:10 UTC. rar 5와 POSIX 날짜의 egg는 세계 시각을 적는다
    let utc = SystemTime::UNIX_EPOCH + Duration::from_secs(1_766_665_810);
    // 알집은 egg의 Windows 날짜에 그 PC의 현지 시각을 적는다: 시계가 같은 12:30:10이어야 한다
    let local = chrono::Local
        .with_ymd_and_hms(2025, 12, 25, 12, 30, 10)
        .unwrap()
        .into();
    for (name, want) in [
        ("rar5.rar", utc),
        ("posix.egg", utc),
        ("deflate.egg", local),
        ("solid.egg", local),
    ] {
        let t = Temp::new();
        extract(&sample(name), &t.0, None, 1, &Progress::default()).unwrap();
        assert_eq!(
            std::fs::metadata(t.0.join("자료/보고서.txt"))
                .unwrap()
                .modified()
                .unwrap(),
            want,
            "{name}"
        );
    }
}
