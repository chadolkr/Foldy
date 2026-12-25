"""시험용 압축 파일을 만든다 (다시 만들 때만 쓴다): python3 make.py <rar 5.5 위치> <rar 7 위치> <7za 위치>

alz·egg는 Linux에서 만드는 프로그램이 없어 형식 설명대로 직접 쓴다. 만든 alz는 원조 unalz 0.65로, egg는 EggDotNet 0.4로도 풀어 보았다 (2026-12-25).
"""
import bz2, hashlib, hmac, os, shutil, struct, subprocess, sys, tempfile, zlib
from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes

U = struct.pack
HERE = os.path.dirname(os.path.abspath(__file__))
PW = open(os.path.join(HERE, "password.txt"), encoding="utf-8").read()
BIG = "".join(f"{i}번째 줄: 압축 풀기 시험입니다.\n" for i in range(3000)).encode()
FILES = [("자료/보고서.txt", "내용입니다".encode()), ("자료/큰 글.txt", BIG), ("자료/빈 파일.txt", b""), ("자료/하위/실행.exe", b"MZ" + bytes(range(256)) * 8)]
DOS = ((2026 - 1980) << 9 | 12 << 5 | 25) << 16 | (21 << 11 | 30 << 5 | 10)
FILETIME = (1766665810 + 11644473600) * 10**7
crc = lambda b: zlib.crc32(b) & 0xFFFFFFFF


def deflate(b):
    c = zlib.compressobj(9, 8, -15)
    return c.compress(b) + c.flush()


def lzma(b):
    """알집처럼: 앞 4바이트, 속성 5바이트, 끝 표시 없는 줄기. 7z 파일 안의 줄기를 꺼낸다 (32바이트 머리 바로 뒤)"""
    with tempfile.TemporaryDirectory() as t:
        src, out = os.path.join(t, "a"), os.path.join(t, "a.7z")
        with open(src, "wb") as f:
            f.write(b)
        subprocess.run([sys.argv[3], "a", "-t7z", "-m0=LZMA:d=1m:lc=3:lp=0:pb=2", "-mhc=off", out, src], check=True, stdout=subprocess.DEVNULL)
        with open(out, "rb") as f:
            d = f.read()
    return b"\x04\x41\x05\x00" + U("<BI", 0x5D, 1 << 20) + d[32 : 32 + struct.unpack_from("<Q", d, 12)[0]]


def noise(i):
    b = b"".join(hashlib.sha256(f"{i}-{j}".encode()).digest() for j in range(4 + i % 9))
    return "".join(chr(97 + (x % (20 + i % 60) + 40) % 26) for x in b).encode("utf-16-le")


class ZipCrypto:
    T = [0] * 256
    for i in range(256):
        c = i
        for _ in range(8):
            c = c >> 1 ^ (0xEDB88320 if c & 1 else 0)
        T[i] = c

    def __init__(self, pw):
        self.k = [305419896, 591751049, 878082192]
        for b in pw:
            self.up(b)

    def up(self, b):
        k, t = self.k, self.T
        k[0] = t[(k[0] ^ b) & 255] ^ k[0] >> 8
        k[1] = ((k[1] + (k[0] & 255)) * 134775813 + 1) & 0xFFFFFFFF
        k[2] = t[(k[2] ^ k[1] >> 24) & 255] ^ k[2] >> 8

    def enc(self, data):
        o = bytearray()
        for b in data:
            t = (self.k[2] | 2) & 0xFFFF
            o.append(b ^ (t * (t ^ 1) >> 8 & 255))
            self.up(b)
        return bytes(o)


def alz(files, pw=None):
    o = b"ALZ\x01\x0a\0\0\0"
    for n, b in files:
        n, d, head = n.encode("cp949"), deflate(b), b""
        if pw and b:
            z = ZipCrypto(pw.encode("cp949"))
            head = z.enc(bytes(range(11)) + bytes([crc(b) >> 24]))
            d = z.enc(d)
        o += b"BLZ\x01" + U("<HBIBB", len(n), 0x20, DOS, 0x40 | bool(pw and b), 0) + U("<BBIII", 2, 0, crc(b), len(d), len(b)) + n + head + d
    return o + b"CLZ\x01" + bytes(8) + b"CLZ\x02"


END = U("<I", 0x08E28222)
field = lambda sig, d: U("<IBH", sig, 0, len(d)) + d


def egg(files, method=1, solid=False, pw=None, aes=False, posix=False):
    o = b"EGGA" + U("<HII", 0x100, 0x1234, 0) + (field(0x24E5A060, b"") if solid else b"") + END
    pack = {0: bytes, 1: deflate, 2: bz2.compress, 4: lzma}[method]
    stream, rest = pack(b"".join(b for _, b in files)) if solid else b"", 0
    for i, (n, b) in enumerate(files):
        o += U("<IIQ", 0x0A8590E3, i, len(b)) + field(0x0A8591AC, n.encode()) + (field(0x1EE922E5, U("<IIIq", 0o100644, 0, 0, 1766665810)) if posix else field(0x2C86950B, U("<QB", FILETIME, 0)))
        last = i == max(j for j, f in enumerate(files) if f[1])
        d = b""
        if solid and b:  # 한 줄기를 파일 수만큼 토막 낸다
            cut = len(stream) if last else rest + 5
            d, rest = stream[rest:cut], cut
        elif b:
            d = pack(b)
        if pw and b:
            if aes:
                salt = bytes(range(16))
                k = hashlib.pbkdf2_hmac("sha1", pw.encode(), salt, 1000, 66)
                e, out = Cipher(algorithms.AES(k[:32]), modes.ECB()).encryptor(), bytearray()
                for c in range(0, len(d), 16):
                    out += bytes(x ^ y for x, y in zip(d[c : c + 16], e.update((c // 16 + 1).to_bytes(16, "little"))))
                d = bytes(out)
                o += field(0x08D1470F, b"\x02" + salt + k[64:66] + hmac.new(k[32:64], d, "sha1").digest()[:10])
            else:
                z = ZipCrypto(pw.encode())
                head = z.enc(bytes(range(11)) + bytes([crc(b) >> 24]))
                d = z.enc(d)
                o += field(0x08D1470F, b"\x00" + head + U("<I", crc(b)))
        o += END
        if b:
            o += U("<IBBIII", 0x02B50C13, method, 0, len(b), len(d), crc(b)) + END + d
    return o + END


def save(name, data):
    with open(os.path.join(HERE, name), "wb") as f:
        f.write(data)


save("plain.alz", alz(FILES))
save("password.alz", alz(FILES, PW))
save("escape.alz", alz([("../../밖.txt", b"x"), ("C:\\a.txt", b"y")]))
save("deflate.egg", egg(FILES))
save("bzip2.egg", egg(FILES, 2))
# 294와 846은 크기를 모르고 풀면 마지막 0x00 한 바이트를 빠뜨리는 내용이다 (드물다: 0~999 가운데 셋)
save("lzma.egg", egg(FILES + [(f"자료/조각/{i}.txt", noise(i)) for i in (294, 846)], 4))
save("posix.egg", egg(FILES, posix=True))
save("solid.egg", egg(FILES, solid=True))
save("password.egg", egg(FILES, pw=PW))
save("aes.egg", egg(FILES, pw=PW, aes=True))

with tempfile.TemporaryDirectory() as t:
    for n, b in FILES:
        p = os.path.join(t, n)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "wb") as f:
            f.write(b)
        os.utime(p, (1766665810, 1766665810))
    os.symlink("/etc/passwd", os.path.join(t, "자료/link"))
    for v, exe in ((4, [sys.argv[1], "a", "-ma4"]), (5, [sys.argv[2], "a"])):
        for kind, opts in {"": [], "-solid-names": ["-s", "-hp" + PW], "-password": ["-p" + PW], "-parts": ["-v2k", "-m0", "-x*/큰*"], "-ppmd": ["-mc63:128t+"]}.items():
            out = os.path.join(t, f"rar{v}{kind}.rar")
            subprocess.run([*exe, "-r", "-idq", "-ol", *opts, out, "자료"], cwd=t, check=True, env={**os.environ, "LC_ALL": "C.UTF-8", "TZ": "UTC"})
    for f in os.listdir(t):
        if f.endswith(".rar"):
            shutil.copy(os.path.join(t, f), HERE)
