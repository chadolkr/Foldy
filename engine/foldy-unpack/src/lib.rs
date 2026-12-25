//! rar, alz, egg를 본다 / 푼다. 모든 출력은 [`Out`] 하나를 거친다: 이름을 고치고, 적힌 크기를 넘는 파일은 멈추고,
//! 이미 있는 파일은 절대 열지 않는다(`create_new`). 푸는 폴더는 Foldy가 새로 만든 빈 폴더다.

pub mod names;

use std::fs::{File, OpenOptions};
use std::io::{self, BufWriter, Write};
use std::path::{Path, PathBuf};
use std::sync::Mutex;
use std::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use std::time::SystemTime;

use names::Planner;
use unalz::archive::AlzArchive;
use unalz::error::AlzError;
use unegg::archive::EggArchive;
use unegg::error::EggError;

#[derive(Debug)]
pub enum Fail {
    /// 암호가 없거나 틀렸다.
    Password,
    /// 망가졌거나 조각이 빠졌다.
    Broken(String),
    /// 아직 모르는 방식.
    Unsupported(String),
    Io(io::Error),
}

pub type Result<T> = std::result::Result<T, Fail>;

impl From<io::Error> for Fail {
    fn from(e: io::Error) -> Self {
        match e.kind() {
            io::ErrorKind::UnexpectedEof | io::ErrorKind::InvalidData => {
                Fail::Broken(e.to_string())
            }
            _ => Fail::Io(e),
        }
    }
}

impl From<rarchive::Error> for Fail {
    fn from(e: rarchive::Error) -> Self {
        use rarchive::Error as E;
        match e {
            E::Io(e) => e.into(),
            E::NeedPassword | E::BadPassword => Fail::Password,
            E::Unsupported("missing volume") => Fail::Broken(e.to_string()),
            E::Unsupported(_) | E::OldFormat => Fail::Unsupported(e.to_string()),
            _ => Fail::Broken(e.to_string()),
        }
    }
}

impl From<AlzError> for Fail {
    fn from(e: AlzError) -> Self {
        match e {
            AlzError::Io(e) | AlzError::CantOpenFile(e) | AlzError::CantOpenDestFile(e) => e.into(),
            AlzError::PasswordNotSet | AlzError::InvalidPassword => Fail::Password,
            AlzError::UnknownCompressionMethod(_) => Fail::Unsupported(e.to_string()),
            _ => Fail::Broken(e.to_string()),
        }
    }
}

impl From<EggError> for Fail {
    fn from(e: EggError) -> Self {
        match e {
            EggError::Io(e) | EggError::CantOpenFile(e) | EggError::CantOpenDestFile(e) => e.into(),
            EggError::PasswordNotSet | EggError::InvalidPassword => Fail::Password,
            EggError::UnknownCompressionMethod(_) | EggError::UnsupportedEncryption(_) => {
                Fail::Unsupported(e.to_string())
            }
            _ => Fail::Broken(e.to_string()),
        }
    }
}

/// 압축 파일 안의 하나.
#[derive(Clone, Debug)]
pub struct Item {
    pub name: String,
    pub folder: bool,
    /// 링크는 풀지 않는다 (폴더 밖을 가리킬 수 있다).
    pub link: bool,
    pub size: u64,
    pub time: Option<SystemTime>,
}

pub struct Listing {
    pub items: Vec<Item>,
    pub encrypted: bool,
}

enum Kind {
    Rar(rarchive::Archive),
    Alz(AlzArchive),
    Egg(EggArchive<unegg::volume::ArchiveReader>),
}

fn open(path: &Path, password: Option<&str>) -> Result<Kind> {
    let mut magic = [0u8; 4];
    io::Read::read_exact(&mut File::open(path)?, &mut magic)?;
    Ok(match &magic {
        b"ALZ\x01" => Kind::Alz(AlzArchive::open(path)?),
        b"EGGA" => Kind::Egg(EggArchive::open_path(path)?),
        b"Rar!" | b"RE~^" => match rarchive::Archive::open_with_password(path, password) {
            Ok(a) => Kind::Rar(a),
            // 이름까지 가린 옛 rar는 틀린 암호로 읽으면 "망가졌다"로 보인다: 암호 없이 열어 보면 가려졌는지 안다
            Err(rarchive::Error::Corrupt(_))
                if password.is_some()
                    && matches!(
                        rarchive::Archive::open(path),
                        Err(rarchive::Error::NeedPassword)
                    ) =>
            {
                return Err(Fail::Password);
            }
            Err(e) => return Err(e.into()),
        },
        _ => return Err(Fail::Broken("not a rar, alz or egg archive".into())),
    })
}

/// 무엇이 들었는지. 이름까지 가린 rar는 암호가 없으면 [`Fail::Password`].
pub fn list(path: &Path, password: Option<&str>) -> Result<Listing> {
    let kind = open(path, password)?;
    if let Some(p) = password {
        check_password(&kind, p)?;
    }
    listing(&kind)
}

fn check_password(kind: &Kind, password: &str) -> Result<()> {
    let ok = match kind {
        Kind::Rar(a) => return Ok(a.verify_password()?),
        Kind::Alz(a) => a.verify_password(password)?,
        Kind::Egg(a) => a.verify_password(password)?,
    };
    if ok { Ok(()) } else { Err(Fail::Password) }
}

fn listing(kind: &Kind) -> Result<Listing> {
    Ok(match kind {
        Kind::Rar(a) => {
            if let Some((_, why)) = a.unsupported() {
                return Err(why.into());
            }
            Listing {
                encrypted: a.needs_password(),
                items: a.entries().iter().map(rar_item).collect(),
            }
        }
        Kind::Alz(a) => {
            if a.is_truncated() {
                return Err(Fail::Broken(
                    "a volume is missing or the file is cut off".into(),
                ));
            }
            Listing {
                encrypted: a.is_encrypted(),
                items: a
                    .entries()
                    .iter()
                    .map(|e| Item {
                        name: e.file_name.clone(),
                        folder: e.is_directory(),
                        link: false,
                        size: e.uncompressed_size,
                        time: e.modified_time(),
                    })
                    .collect(),
            }
        }
        Kind::Egg(a) => Listing {
            encrypted: a.is_encrypted(),
            items: a
                .entries()
                .iter()
                .map(|e| Item {
                    name: e.file_name.clone(),
                    folder: e.is_directory(),
                    link: false,
                    size: e.uncompressed_size,
                    // 알집은 Windows 날짜를 세계 시각이 아니라 현지 시각으로 적는다
                    time: if e.utc_time {
                        e.modified_time()
                    } else {
                        e.modified_time().and_then(wall_clock)
                    },
                })
                .collect(),
        },
    })
}

fn rar_item(e: &rarchive::Entry) -> Item {
    Item {
        name: rar_name(e),
        folder: e.is_dir,
        link: e.is_link,
        size: e.size,
        time: e.mtime.or_else(|| e.dos_time.and_then(dos_time)),
    }
}

/// 아주 옛날 rar에는 유니코드 이름이 없다: 한국어 Windows의 글자표(CP949)로 읽는다.
fn rar_name(e: &rarchive::Entry) -> String {
    if e.name.contains('\u{fffd}') {
        let raw = e.raw_name.split(|b| *b == 0).next().unwrap_or_default();
        let (text, _, bad) = encoding_rs::EUC_KR.decode(raw);
        if !bad {
            return text.into_owned();
        }
    }
    e.name.clone()
}

/// 세계 시각으로 읽은 값이 사실은 현지 시계의 시각일 때 바로잡는다.
fn wall_clock(t: SystemTime) -> Option<SystemTime> {
    use chrono::{DateTime, Local, TimeZone, Utc};
    let at = DateTime::<Utc>::from(t).naive_utc();
    Local.from_local_datetime(&at).earliest().map(Into::into)
}

/// DOS 날짜(그 PC의 현지 시각).
fn dos_time(t: u32) -> Option<SystemTime> {
    use chrono::{Local, NaiveDate, TimeZone};
    let (d, t) = (t >> 16, t & 0xffff);
    let day = NaiveDate::from_ymd_opt(1980 + (d >> 9) as i32, d >> 5 & 15, d & 31)?;
    let at = day.and_hms_opt(t >> 11, t >> 5 & 63, ((t & 31) * 2).min(59))?;
    Local.from_local_datetime(&at).earliest().map(Into::into)
}

/// 푸는 동안의 진행: 다른 스레드가 읽는다.
#[derive(Default)]
pub struct Progress {
    pub files: AtomicU64,
    pub bytes: AtomicU64,
    pub name: Mutex<String>,
}

/// `to`(빈 폴더) 안에 모두 푼다.
pub fn extract(
    path: &Path,
    to: &Path,
    password: Option<&str>,
    threads: usize,
    progress: &Progress,
) -> Result<()> {
    let kind = open(path, password)?;
    let list = listing(&kind)?;
    if list.encrypted {
        check_password(&kind, password.ok_or(Fail::Password)?)?;
    }
    let mut planner = Planner::default();
    let mut targets = Vec::with_capacity(list.items.len());
    for i in &list.items {
        let target = if i.link {
            None
        } else if i.folder {
            if let Some(d) = Planner::folder(&i.name) {
                std::fs::create_dir_all(to.join(d))?;
            }
            None
        } else {
            planner.file(&i.name).map(|p| to.join(p))
        };
        if let Some(dir) = target.as_deref().and_then(Path::parent) {
            std::fs::create_dir_all(dir)?;
        }
        targets.push(target);
    }
    let plan = Plan {
        items: &list.items,
        targets: &targets,
        progress,
    };
    let done = match kind {
        Kind::Rar(a) => rar(&a, &plan, threads),
        Kind::Alz(a) => each(
            a,
            &plan,
            threads,
            || Ok(AlzArchive::open(path)?),
            |a, i, out| Ok(a.extract_to(i, out, password)?),
        ),
        Kind::Egg(a) if a.is_solid() => egg_solid(a, &plan, password),
        Kind::Egg(a) => each(
            a,
            &plan,
            threads,
            || Ok(EggArchive::open_path(path)?),
            |a, i, out| Ok(a.extract_to(i, out, password)?),
        ),
    };
    match done {
        // 옛 방식은 틀린 암호를 미리 다 알아내지 못한다: 한 파일도 못 풀고 내용이 맞지 않으면 암호가 틀린 것이다
        Err(Fail::Broken(_)) if list.encrypted && progress.files.load(Ordering::Relaxed) == 0 => {
            Err(Fail::Password)
        }
        r => r,
    }
}

struct Plan<'a> {
    items: &'a [Item],
    targets: &'a [Option<PathBuf>],
    progress: &'a Progress,
}

impl Plan<'_> {
    fn create(&self, i: usize) -> io::Result<Option<Out<'_>>> {
        let Some(path) = self.targets[i].as_deref() else {
            return Ok(None);
        };
        let file = OpenOptions::new().write(true).create_new(true).open(path)?;
        self.progress
            .name
            .lock()
            .unwrap()
            .clone_from(&self.items[i].name);
        Ok(Some(Out {
            file: BufWriter::with_capacity(1 << 17, file),
            left: self.items[i].size,
            time: self.items[i].time,
            progress: self.progress,
        }))
    }
}

/// 푸는 파일 하나.
struct Out<'a> {
    file: BufWriter<File>,
    left: u64,
    time: Option<SystemTime>,
    progress: &'a Progress,
}

impl Write for Out<'_> {
    fn write(&mut self, b: &[u8]) -> io::Result<usize> {
        // 적힌 크기보다 크다: 드라이브를 채우려는 파일일 수 있다
        self.left = self.left.checked_sub(b.len() as u64).ok_or_else(|| {
            io::Error::new(io::ErrorKind::InvalidData, "larger than its stated size")
        })?;
        self.file.write_all(b)?;
        self.progress
            .bytes
            .fetch_add(b.len() as u64, Ordering::Relaxed);
        Ok(b.len())
    }

    fn flush(&mut self) -> io::Result<()> {
        self.file.flush()
    }
}

impl Out<'_> {
    fn finish(mut self) -> io::Result<()> {
        self.file.flush()?;
        if self.left != 0 {
            return Err(io::Error::new(
                io::ErrorKind::InvalidData,
                "smaller than its stated size",
            ));
        }
        if let Some(t) = self.time {
            let _ = self.file.get_ref().set_modified(t); // 날짜를 못 적어도 내용은 맞다
        }
        self.progress.files.fetch_add(1, Ordering::Relaxed);
        Ok(())
    }
}

/// 파일마다 따로 풀 수 있는 것: 스레드마다 압축 파일을 따로 열어 하나씩 나눠 맡는다.
fn each<A>(
    first: A,
    plan: &Plan<'_>,
    threads: usize,
    reopen: impl Fn() -> Result<A> + Sync,
    one: impl Fn(&mut A, usize, &mut Out<'_>) -> Result<()> + Sync,
) -> Result<()> {
    let next = AtomicUsize::new(0);
    let stop = AtomicBool::new(false);
    let work = |a: &mut A| -> Result<()> {
        while !stop.load(Ordering::Relaxed) {
            let i = next.fetch_add(1, Ordering::Relaxed);
            if i >= plan.items.len() {
                break;
            }
            if let Some(mut out) = plan.create(i)? {
                one(a, i, &mut out)?;
                out.finish()?;
            }
        }
        Ok(())
    };
    let guarded = |a: &mut A| {
        let r = work(a);
        if r.is_err() {
            stop.store(true, Ordering::Relaxed);
        }
        r
    };
    let mut first = first;
    std::thread::scope(|s| {
        let others: Vec<_> = (1..threads.min(plan.items.len()))
            .map(|_| s.spawn(|| reopen().and_then(|mut a| guarded(&mut a))))
            .collect();
        let mut result = guarded(&mut first);
        for o in others {
            let r = o
                .join()
                .unwrap_or_else(|_| Err(Fail::Broken("the decoder stopped".into())));
            if result.is_ok() {
                result = r;
            }
        }
        result
    })
}

/// 이어 압축한 egg: 처음부터 차례로만 풀 수 있다.
fn egg_solid(
    mut a: EggArchive<unegg::volume::ArchiveReader>,
    plan: &Plan<'_>,
    password: Option<&str>,
) -> Result<()> {
    /// 부품이 `'static` 쓰기만 받아서, 받은 조각을 채널로 넘겨 밖에서 쓴다.
    enum Piece {
        Start(usize),
        Data(Vec<u8>),
    }
    struct Send(std::sync::mpsc::SyncSender<Piece>);
    impl Write for Send {
        fn write(&mut self, b: &[u8]) -> io::Result<usize> {
            self.0
                .send(Piece::Data(b.to_vec()))
                .map_err(|_| io::ErrorKind::BrokenPipe)?;
            Ok(b.len())
        }
        fn flush(&mut self) -> io::Result<()> {
            Ok(())
        }
    }

    // 안의 번호(file_id)는 겹칠 수 있으니 차례로 센다: 폴더가 아닌 것이 순서대로 온다
    let mut order = plan
        .items
        .iter()
        .enumerate()
        .filter(|(_, i)| !i.folder)
        .map(|(n, _)| n)
        .collect::<Vec<_>>()
        .into_iter();
    let (tx, rx) = std::sync::mpsc::sync_channel::<Piece>(64);
    std::thread::scope(|s| {
        let writer = s.spawn(move || -> io::Result<()> {
            let mut out: Option<Out<'_>> = None;
            for p in rx {
                match p {
                    Piece::Start(i) => {
                        if let Some(o) = out.take() {
                            o.finish()?;
                        }
                        out = plan.create(i)?;
                    }
                    Piece::Data(b) => {
                        if let Some(o) = out.as_mut() {
                            o.write_all(&b)?;
                        }
                    }
                }
            }
            out.map_or(Ok(()), Out::finish)
        });
        let read = a.extract_with(password, |_| {
            let i = order.next().ok_or(EggError::CorruptedFile)?;
            tx.send(Piece::Start(i))
                .map_err(|_| io::Error::from(io::ErrorKind::BrokenPipe))?;
            Ok(Some(Box::new(Send(tx.clone())) as Box<dyn Write>))
        });
        drop(tx);
        let wrote = writer
            .join()
            .unwrap_or_else(|_| Err(io::Error::other("the writer stopped")));
        // 쓰기가 먼저 실패하면 읽기는 "받는 쪽이 없다"로 끝난다: 진짜 까닭은 쓰기 쪽에 있다.
        // 거꾸로 읽기가 실패하면 쓰던 파일은 당연히 덜 찼다
        match (read, wrote) {
            (Err(e), Ok(())) => Err(e.into()),
            (Err(e), Err(w)) if w.kind() == io::ErrorKind::InvalidData => Err(e.into()),
            (_, Err(w)) => Err(w.into()),
            (Ok(()), Ok(())) => Ok(()),
        }
    })
}

fn rar(a: &rarchive::Archive, plan: &Plan<'_>, threads: usize) -> Result<()> {
    struct ToDisk<'a> {
        plan: &'a Plan<'a>,
        /// 이 부품은 몇 번째인지 알려 주지 않는다: 목록 안의 자리(주소)로 안다.
        base: *const rarchive::Entry,
        out: Option<Out<'a>>,
    }
    // SAFETY: `base`는 주소를 견주는 데만 쓰고 읽지 않는다.
    unsafe impl std::marker::Send for ToDisk<'_> {}
    impl rarchive::Sink for ToDisk<'_> {
        fn begin(&mut self, e: &rarchive::Entry) -> io::Result<bool> {
            if e.is_dir {
                return Ok(false);
            }
            let at = (e as *const rarchive::Entry as usize).wrapping_sub(self.base as usize)
                / std::mem::size_of::<rarchive::Entry>();
            if at >= self.plan.items.len() {
                return Err(io::Error::other("unexpected entry"));
            }
            self.out = self.plan.create(at)?;
            Ok(self.out.is_some())
        }
        fn data(&mut self, b: &[u8]) -> io::Result<()> {
            self.out.as_mut().map_or(Ok(()), |o| o.write_all(b))
        }
        fn end(&mut self, _: &rarchive::Entry) -> io::Result<()> {
            self.out.take().map_or(Ok(()), Out::finish)
        }
    }
    let base = a.entries().as_ptr() as usize;
    Ok(a.extract_parallel(threads, || ToDisk {
        plan,
        base: base as *const _,
        out: None,
    })?)
}
