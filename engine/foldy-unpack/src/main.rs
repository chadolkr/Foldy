//! `foldy-unpack.exe` — 7-Zip으로 풀 수 없는 rar, alz, egg를 푸는 도우미. Foldy가 따로 띄운다:
//! 망가진 압축 파일이 푸는 코드를 멈추게 해도 Foldy는 그대로 있고, 그만두면 이 프로그램만 끝내면 된다.
//!
//! ```text
//! foldy-unpack l <압축 파일>                      무엇이 들었는지: "E"(암호 있음), "F<탭>크기<탭>이름"
//! foldy-unpack x <압축 파일> <빈 폴더> <스레드>   풀기: "P<탭>파일 수<탭>바이트<탭>이름"
//! ```
//! 암호는 다른 프로그램이 볼 수 있는 명령줄이 아니라 표준 입력 한 줄(UTF-8)로 받는다. 비면 암호 없음.
//! 끝나는 값: 0 다 됨, 2 암호, 3 망가짐, 4 모르는 방식, 5 드라이브가 가득 참, 1 그 밖. 까닭은 표준 오류에 적는다.

use std::io::{self, BufRead, BufWriter, Write};
use std::path::Path;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::Duration;

use foldy_unpack::{Fail, Progress, extract, list};

fn main() {
    let args: Vec<_> = std::env::args_os().skip(1).collect();
    let mut line = String::new();
    let _ = io::stdin().lock().read_line(&mut line);
    let password = Some(line.trim_end_matches(['\r', '\n'])).filter(|p| !p.is_empty());
    let done = match (args.first().and_then(|a| a.to_str()), args.len()) {
        (Some("l"), 2) => show(Path::new(&args[1]), password),
        (Some("x"), 4) => {
            let threads = args[3].to_str().and_then(|t| t.parse().ok()).unwrap_or(1);
            unpack(Path::new(&args[1]), Path::new(&args[2]), password, threads)
        }
        _ => {
            eprintln!("foldy-unpack l <archive> | x <archive> <empty folder> <threads>");
            std::process::exit(1);
        }
    };
    let Err(why) = done else { return };
    let code = match why {
        Fail::Password => 2,
        Fail::Broken(m) => {
            eprintln!("{m}");
            3
        }
        Fail::Unsupported(m) => {
            eprintln!("{m}");
            4
        }
        Fail::Io(e) => {
            eprintln!("{e}");
            if matches!(
                e.kind(),
                io::ErrorKind::StorageFull | io::ErrorKind::QuotaExceeded
            ) {
                5
            } else {
                1
            }
        }
    };
    std::process::exit(code);
}

/// 줄과 칸을 나누는 글자가 이름에 있으면 바꾼다.
fn plain(name: &str) -> String {
    name.replace(|c: char| c < ' ', "_")
}

fn show(archive: &Path, password: Option<&str>) -> Result<(), Fail> {
    let l = list(archive, password)?;
    let mut out = BufWriter::new(io::stdout().lock());
    if l.encrypted {
        writeln!(out, "E")?;
    }
    for i in l.items.iter().filter(|i| !i.folder && !i.link) {
        writeln!(out, "F\t{}\t{}", i.size, plain(&i.name))?;
    }
    out.flush()?;
    Ok(())
}

fn unpack(archive: &Path, to: &Path, password: Option<&str>, threads: usize) -> Result<(), Fail> {
    let progress = Progress::default();
    let over = AtomicBool::new(false);
    std::thread::scope(|s| {
        let teller = s.spawn(|| {
            while !over.load(Ordering::Relaxed) {
                std::thread::park_timeout(Duration::from_millis(150));
                let name = plain(&progress.name.lock().unwrap());
                let (files, bytes) = (
                    progress.files.load(Ordering::Relaxed),
                    progress.bytes.load(Ordering::Relaxed),
                );
                // Foldy가 없어졌으면 더 풀 까닭이 없다
                if writeln!(io::stdout(), "P\t{files}\t{bytes}\t{name}").is_err() {
                    std::process::exit(1);
                }
            }
        });
        let r = extract(archive, to, password, threads.max(1), &progress);
        over.store(true, Ordering::Relaxed);
        teller.thread().unpark();
        r
    })
}
