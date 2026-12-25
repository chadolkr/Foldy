//! 압축 파일 안의 이름을 푸는 폴더 안의 안전한 위치로 바꾼다. C# `Extractor.SafePath`와 같은 규칙.

use std::collections::HashSet;
use std::path::PathBuf;

/// `..`, 드라이브, 맨 앞의 `/`로 폴더 밖에 쓰는 일("zip slip")이 없게 조각마다 고친다. 담을 이름이 없으면 `None`.
pub fn safe_path(name: &str) -> Option<Vec<String>> {
    let parts: Vec<&str> = name
        .split(['/', '\\'])
        .filter(|p| !p.is_empty() && *p != ".")
        .collect();
    if parts.is_empty() || parts.contains(&"..") {
        return None;
    }
    Some(parts.into_iter().map(safe_name).collect())
}

/// Windows가 받지 않는 글자와 이름(CON 등), 끝의 점·빈칸을 고친다.
pub fn safe_name(part: &str) -> String {
    let s: String = part
        .chars()
        .map(|c| {
            if c < ' ' || "<>:\"/\\|?*".contains(c) {
                '_'
            } else {
                c
            }
        })
        .collect();
    let t = s.trim_end_matches(['.', ' ']);
    if t.is_empty() {
        return "_".into();
    }
    let stem = t.split('.').next().unwrap_or("").trim_end().to_uppercase();
    let numbered = (stem.starts_with("COM") || stem.starts_with("LPT"))
        && stem.len() == 4
        && matches!(stem.as_bytes()[3], b'1'..=b'9');
    if numbered || matches!(stem.as_str(), "CON" | "PRN" | "AUX" | "NUL") {
        format!("_{t}")
    } else {
        t.into()
    }
}

/// 대소문자만 다른 이름은 Windows에서 같은 파일이다: 뒤의 것에 " (2)"를 붙인다.
#[derive(Default)]
pub struct Planner {
    used: HashSet<String>,
}

impl Planner {
    pub fn file(&mut self, name: &str) -> Option<PathBuf> {
        let mut parts = safe_path(name)?;
        let last = parts.pop()?;
        let dir: PathBuf = parts.iter().collect();
        let (stem, ext) = match last.rfind('.') {
            Some(i) if i > 0 => last.split_at(i),
            _ => (last.as_str(), ""),
        };
        let mut free = dir.join(&last);
        let mut n = 2;
        while !self.used.insert(free.to_string_lossy().to_lowercase()) {
            free = dir.join(format!("{stem} ({n}){ext}"));
            n += 1;
        }
        Some(free)
    }

    pub fn folder(name: &str) -> Option<PathBuf> {
        Some(safe_path(name)?.iter().collect())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn names_never_leave_the_folder() {
        for bad in ["../a", "a/../../b", "..\\a", "", "/", "./."] {
            assert_eq!(safe_path(bad), None, "{bad}");
        }
        assert_eq!(safe_path("/etc/passwd").unwrap(), ["etc", "passwd"]);
        assert_eq!(
            safe_path("C:\\Windows\\a.txt").unwrap(),
            ["C_", "Windows", "a.txt"]
        );
        assert_eq!(safe_path("\\\\server\\x").unwrap(), ["server", "x"]);
    }

    #[test]
    fn names_windows_refuses_are_changed() {
        assert_eq!(safe_name("CON.txt"), "_CON.txt");
        assert_eq!(safe_name("com1"), "_com1");
        assert_eq!(safe_name("a:b?.txt. "), "a_b_.txt");
        assert_eq!(safe_name("..."), "_");
        assert_eq!(safe_name("한글 보고서.hwp"), "한글 보고서.hwp");
    }

    #[test]
    fn names_differing_only_in_case_get_a_number() {
        let mut p = Planner::default();
        assert_eq!(p.file("a/B.txt").unwrap(), PathBuf::from("a").join("B.txt"));
        assert_eq!(
            p.file("A/b.TXT").unwrap(),
            PathBuf::from("A").join("b (2).TXT")
        );
    }
}
