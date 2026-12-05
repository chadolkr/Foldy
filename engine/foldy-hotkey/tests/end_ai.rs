//! `foldy-hotkey.exe --end-ai-connections`가 AI 연결용 Foldy(`--mcp`)만 끝내고 창 있는 Foldy는 두는지 실제 프로세스로 본다.
//! 이 PC에 떠 있는 단축키 도우미·AI 연결용 Foldy도 끝낸다 (설치 때와 같다: 다음 로그인이나 Foldy를 켤 때 다시 뜬다).
//! cmd.exe 복사본을 Foldy.exe라는 이름으로 띄워 흉내 낸다 (ping으로 30초쯤 살아 있다).
#![cfg(windows)]

use std::path::{Path, PathBuf};
use std::process::{Child, Command};
use std::time::{Duration, Instant};

fn fake_foldy(dir: &Path, mcp: bool) -> Child {
    let exe = dir.join("Foldy.exe");
    if !exe.exists() {
        let cmd = PathBuf::from(std::env::var("SystemRoot").unwrap()).join(r"System32\cmd.exe");
        std::fs::copy(cmd, &exe).unwrap();
    }
    let mut c = Command::new(&exe);
    c.args(["/c", "ping", "-n", "30", "127.0.0.1", ">nul"]);
    if mcp {
        c.args(["&", "rem", "--mcp"]);
    }
    c.spawn().unwrap()
}

fn ended_within(child: &mut Child, limit: Duration) -> bool {
    let t = Instant::now();
    while t.elapsed() < limit {
        if child.try_wait().unwrap().is_some() {
            return true;
        }
        std::thread::sleep(Duration::from_millis(50));
    }
    false
}

#[test]
fn ends_ai_connection_foldy_but_not_the_window_one() {
    let dir = std::env::temp_dir().join(format!("foldy-end-ai-{}", std::process::id()));
    std::fs::create_dir_all(&dir).unwrap();
    let mut ai = fake_foldy(&dir, true);
    let mut window = fake_foldy(&dir, false);
    std::thread::sleep(Duration::from_millis(500));

    let t = Instant::now();
    let status = Command::new(env!("CARGO_BIN_EXE_foldy-hotkey")).arg("--end-ai-connections").status().unwrap();
    let took = t.elapsed();
    assert!(status.success());
    assert!(took < Duration::from_secs(3), "오래 걸림: {took:?}");
    assert!(ended_within(&mut ai, Duration::from_secs(3)), "AI 연결용 Foldy가 끝나지 않음");
    assert!(!ended_within(&mut window, Duration::from_secs(1)), "창 있는 Foldy는 두어야 함");

    let _ = window.kill();
    let _ = window.wait();
    let _ = std::fs::remove_dir_all(&dir);
}
