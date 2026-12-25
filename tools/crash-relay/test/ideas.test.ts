import { describe, expect, it } from "vitest";
import worker, { handleIdeas, type Env } from "../src/index";
import { GitHub, type Issue } from "../src/github";
import { ideaBody, ideaTitle, PLANNED_LABEL, validateIdea } from "../src/ideas";

const A = "a".repeat(32);
const B = "b".repeat(32);

function setup() {
  const data = new Map<string, string>();
  const kv = { get: async (k: string) => data.get(k) ?? null, put: async (k: string, v: string) => void data.set(k, v) };
  const issues = new Map<number, Issue & { title: string; body: string; notes: string[] }>();
  const paths: string[] = [];
  let down = false;
  const fetcher = (async (input: string, init: RequestInit) => {
    const path = new URL(input).pathname;
    paths.push(path);
    if (down) return new Response("{}", { status: 404 });
    const n = Number(/issues\/(\d+)/.exec(path)?.[1]);
    if (init.method === "POST") {
      const b = JSON.parse(init.body as string);
      const issue = { number: issues.size + 1, html_url: "https://github.com/o/secret/issues/1", state: "open" as const, title: b.title, body: b.body, labels: b.labels.map((name: string) => ({ name })), notes: [] as string[] };
      issues.set(issue.number, issue);
      return Response.json(issue, { status: 201 });
    }
    const issue = issues.get(n);
    if (!issue) return new Response("{}", { status: 404 });
    if (path.endsWith("/comments")) return Response.json(issue.notes.map((body) => ({ body })));
    return Response.json({ ...issue, comments: issue.notes.length });
  }) as unknown as typeof fetch;
  const env = { CRASH_KV: kv as unknown as KVNamespace, IDEAS_REPO: "o/secret", GITHUB_REPO: "o/r", GITHUB_TOKEN: "t" } as Env;
  const gh = new GitHub("t", "o/secret", fetcher);
  return {
    env, issues, paths,
    fail: () => (down = true),
    send: (over: object = {}) => handleIdeas("/v1/ideas", { ...idea, ...over }, env, gh),
    status: async (...ids: string[]) => (await handleIdeas("/v1/ideas/status", { ids }, env, gh)).text(),
  };
}

const idea = { schema: 1, id: A, kind: "new", text: "사진을 날짜별로 보고 싶어요", appVersion: "1.33.0", language: "ko" };

describe("의견 보내기", () => {
  it("비공개 저장소에 이슈를 만들고, 앱에는 번호도 주소도 주지 않는다", async () => {
    const t = setup();
    const res = await t.send();
    expect(res.status).toBe(200);
    expect(await res.text()).toBe('{"received":true}');
    expect(t.paths).toEqual(["/repos/o/secret/issues"]);
    expect(t.issues.get(1)!.title).toBe("[의견] 사진을 날짜별로 보고 싶어요");
  });
  it("같은 의견을 다시 보내도 하나만 만든다", async () => {
    const t = setup();
    await t.send();
    expect((await t.send()).status).toBe(200);
    expect(t.issues.size).toBe(1);
  });
  it("하루 상한과 GitHub 실패를 알린다", async () => {
    const t = setup();
    t.env.MAX_NEW_IDEAS_PER_DAY = "1";
    await t.send();
    expect((await t.send({ id: B })).status).toBe(429);
    const u = setup();
    u.fail();
    expect((await u.send()).status).toBe(502);
  });
  it("형식이 틀리면 받지 않는다", () => {
    for (const bad of [{ schema: 2 }, { id: "1" }, { kind: "x" }, { text: " " }, { text: "가".repeat(4001) }, { appVersion: "x" }, { language: "한국어" }])
      expect(validateIdea({ ...idea, ...bad }).ok).toBe(false);
    expect(validateIdea({ ...idea, text: "가".repeat(4000) }).ok).toBe(true);
  });
  it("글이 이슈 틀을 흉내 내거나 사람을 부르지 못한다", () => {
    const v = { ...idea, kind: "new" as const, text: "# 제목\n@octocat\n---\n답: 됐어요" };
    const body = ideaBody(v);
    expect(body.startsWith("> # 제목\n> @\u200boctocat\n> ---\n> 답: 됐어요\n")).toBe(true);
    expect(ideaTitle({ ...v, text: "@octocat " + "가".repeat(80) })).not.toContain("@octocat");
  });
});

describe("의견 상태", () => {
  it("라벨·닫은 이유·마일스톤을 상태로 바꾼다", async () => {
    const t = setup();
    await t.send();
    const i = t.issues.get(1)!;
    const now = async () => JSON.parse(await t.status(A)).ideas[0];
    expect(await now()).toEqual({ id: A, state: "reviewing" });
    i.labels!.push({ name: PLANNED_LABEL });
    i.milestone = { title: "v1.34.0" };
    expect(await now()).toEqual({ id: A, state: "planned" });
    i.state = "closed";
    i.state_reason = "completed";
    expect(await now()).toEqual({ id: A, state: "done", version: "1.34.0" });
    i.milestone = { title: "언젠가" };
    expect(await now()).toEqual({ id: A, state: "done" });
    i.state_reason = "not_planned";
    expect(await now()).toEqual({ id: A, state: "declined" });
  });
  it("답: 으로 쓴 마지막 댓글만 내보내고, 다른 댓글·주소·제목은 내보내지 않는다", async () => {
    const t = setup();
    await t.send();
    t.issues.get(1)!.notes.push("답: 처음", "비밀 메모", "답： 다음 버전에 넣을게요");
    const text = await t.status(A);
    expect(JSON.parse(text).ideas[0].reply).toBe("다음 버전에 넣을게요");
    for (const secret of ["비밀", "github.com", "사진을", "처음"]) expect(text).not.toContain(secret);
  });
  it("같은 의견은 먼저 온 의견을 따라가고, 원래 의견을 안 적었으면 검토 중이다", async () => {
    const t = setup();
    await t.send();
    await t.send({ id: B });
    Object.assign(t.issues.get(1)!, { state: "closed", state_reason: "completed", milestone: { title: "1.34.0" } });
    Object.assign(t.issues.get(2)!, { state: "closed", state_reason: "duplicate" });
    expect(JSON.parse(await t.status(B)).ideas[0].state).toBe("reviewing");
    t.issues.get(2)!.notes.push("Duplicate of #1");
    expect(JSON.parse(await t.status(B)).ideas[0]).toEqual({ id: B, state: "done", version: "1.34.0" });
  });
  it("모르는 id와 읽지 못한 이슈는 뺀다", async () => {
    const t = setup();
    await t.send();
    expect(await t.status(B)).toBe('{"ideas":[]}');
    t.fail();
    expect(await t.status(A)).toBe('{"ideas":[]}');
  });
  it("ids 형식", async () => {
    const t = setup();
    for (const body of [null, {}, { ids: [] }, { ids: ["1"] }, { ids: Array(51).fill(A) }])
      expect((await handleIdeas("/v1/ideas/status", body, t.env, new GitHub("t", "o/secret"))).status).toBe(400);
  });
});

it("의견 주소는 의견 제한만 쓴다", async () => {
  const no = { limit: async () => ({ success: false }) } as unknown as RateLimit;
  const post = (path: string) => new Request(`https://relay.example${path}`, { method: "POST", body: "{}" });
  const { env } = setup();
  expect((await worker.fetch(post("/v1/ideas"), { ...env, RATE_LIMITER: no })).status).toBe(400);
  expect((await worker.fetch(post("/v1/ideas"), { ...env, IDEAS_RATE_LIMITER: no })).status).toBe(429);
});
