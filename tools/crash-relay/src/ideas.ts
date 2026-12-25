// 사용자 의견. POST /v1/ideas (보내기), POST /v1/ideas/status (내 의견이 어떻게 됐는지).
// 의견은 비공개 저장소(IDEAS_REPO)의 이슈가 된다. 앱에는 이슈 번호·주소·제목을 돌려주지 않는다:
// 보낸 PC만 아는 임의의 id로 물었을 때 상태와, 개발자가 "답:"으로 시작해 쓴 글만 준다.
//
// 개발자가 휴대폰 GitHub 앱에서 정하는 방법 (docs/ideas.md):
//   열려 있음 = 검토 중 · 라벨 "반영하기로 함" = 반영하기로 함
//   Close as completed = 반영됨 (마일스톤 이름이 1.33.0 같은 버전이면 함께 알린다)
//   Close as not planned = 이번엔 어려움 · 댓글 "Duplicate of #12" = 12번의 상태를 따라간다

import type { GitHub, Issue } from "./github";
import { neutralizeMarkdown } from "./scrub";

export const IDEA_LIMITS = { bodyBytes: 32 * 1024, text: 4000, statusIds: 50, reply: 1000 } as const;
export const PLANNED_LABEL = "반영하기로 함";

export interface Idea {
  id: string;
  kind: "new" | "improve";
  text: string;
  appVersion: string;
  language: string;
}

export type IdeaState = "reviewing" | "planned" | "done" | "declined";

export interface IdeaStatus {
  id: string;
  state: IdeaState;
  /** 반영된 버전 (마일스톤이 버전 모양일 때만) */
  version?: string;
  reply?: string;
}

export interface IdeasEnv {
  CRASH_KV: KVNamespace;
  /** 하루에 새로 받는 의견 상한 */
  MAX_NEW_IDEAS_PER_DAY?: string;
}

export class IdeasLimitError extends Error {}

const ID = /^[0-9a-f]{32}$/;
const VERSION = /^\d+\.\d+\.\d+$/;

export function validateIdea(input: unknown): { ok: true; idea: Idea } | { ok: false; error: string } {
  if (typeof input !== "object" || input === null) return { ok: false, error: "본문이 JSON 객체가 아님" };
  const o = input as Record<string, unknown>;
  if (o.schema !== 1) return { ok: false, error: "지원하지 않는 schema" };
  if (typeof o.id !== "string" || !ID.test(o.id)) return { ok: false, error: "id 형식 오류" };
  if (o.kind !== "new" && o.kind !== "improve") return { ok: false, error: "kind 형식 오류" };
  if (typeof o.text !== "string" || o.text.trim() === "") return { ok: false, error: "text가 비어 있음" };
  if (o.text.length > IDEA_LIMITS.text) return { ok: false, error: "text가 너무 김" };
  if (typeof o.appVersion !== "string" || !VERSION.test(o.appVersion)) return { ok: false, error: "appVersion 형식 오류" };
  if (typeof o.language !== "string" || !/^[A-Za-z-]{2,12}$/.test(o.language)) return { ok: false, error: "language 형식 오류" };
  return { ok: true, idea: { id: o.id, kind: o.kind, text: o.text.trim(), appVersion: o.appVersion, language: o.language } };
}

export function validateIds(input: unknown): string[] | undefined {
  const ids = (input as { ids?: unknown } | null)?.ids;
  if (!Array.isArray(ids) || ids.length === 0 || ids.length > IDEA_LIMITS.statusIds) return undefined;
  return ids.every((i): i is string => typeof i === "string" && ID.test(i)) ? [...new Set(ids)] : undefined;
}

export async function submitIdea(idea: Idea, env: IdeasEnv, gh: GitHub, now = new Date()): Promise<void> {
  // 답을 못 받아 다시 보낸 같은 의견은 한 번만 만든다
  if (await env.CRASH_KV.get(`idea:${idea.id}`)) return;

  const day = `ideas-daily:${now.toISOString().slice(0, 10)}`;
  const used = Number((await env.CRASH_KV.get(day)) ?? "0");
  if (used >= Number(env.MAX_NEW_IDEAS_PER_DAY ?? "200")) throw new IdeasLimitError("오늘 받을 수 있는 의견 수를 넘었습니다");

  const issue = await gh.createIssue(ideaTitle(idea), ideaBody(idea), ["의견", idea.kind === "new" ? "새 기능" : "기능 개선"]);
  await env.CRASH_KV.put(`idea:${idea.id}`, String(issue.number));
  await env.CRASH_KV.put(day, String(used + 1), { expirationTtl: 60 * 60 * 48 });
}

export function ideaTitle(idea: Idea): string {
  const first = neutralizeMarkdown(idea.text.split(/\r?\n/)[0].replace(/\s+/g, " ").trim());
  const chars = [...first];
  return `[의견] ${chars.length > 60 ? `${chars.slice(0, 59).join("")}…` : first}`;
}

export function ideaBody(idea: Idea): string {
  // 사용자 글은 인용으로 넣는다: 글 속의 제목·표 같은 마크다운이 본문 틀을 흉내 내지 못한다
  const quoted = neutralizeMarkdown(idea.text).split(/\r?\n/).map((l) => `> ${l}`).join("\n");
  return [
    quoted,
    "",
    `${idea.kind === "new" ? "새 기능" : "기능 개선"} · Foldy ${idea.appVersion} · 언어 ${idea.language}`,
    "",
    "---",
    `정하기: 라벨 **${PLANNED_LABEL}** · 배포했으면 **Close as completed** · 안 하면 **Close as not planned**`,
    "보낸 사람에게 할 말은 **답:** 으로 시작하는 댓글로 쓰면 Foldy에 보여요. 다른 댓글은 보이지 않아요.",
  ].join("\n");
}

/** 모르는 id는 뺀다 (앱은 알던 상태를 그대로 둔다). */
export async function ideaStatuses(ids: string[], env: IdeasEnv, gh: GitHub): Promise<IdeaStatus[]> {
  const found = await Promise.all(
    ids.map(async (id) => {
      const number = Number(await env.CRASH_KV.get(`idea:${id}`));
      if (!number) return undefined;
      try {
        return { id, ...(await issueStatus(number, gh)) };
      } catch (e) {
        console.error("의견 상태 읽기 실패", e);
        return undefined;
      }
    }),
  );
  return found.filter((s) => s !== undefined);
}

async function issueStatus(number: number, gh: GitHub): Promise<Omit<IdeaStatus, "id">> {
  let issue = await gh.getIssue(number);
  let comments = await commentsOf(issue, gh);
  let reply = replyIn(comments);
  const original = comments.map((c) => /^Duplicate of #(\d+)\s*$/im.exec(c)?.[1]).findLast((n) => n !== undefined);
  if (original && Number(original) !== number) {
    // 같은 의견은 먼저 온 의견의 상태를 따라간다 (한 번만)
    issue = await gh.getIssue(Number(original));
    if (!reply) {
      comments = await commentsOf(issue, gh);
      reply = replyIn(comments);
    }
  }
  const state = stateOf(issue);
  const milestone = issue.milestone?.title.replace(/^v/, "");
  return {
    state,
    ...(state === "done" && milestone && VERSION.test(milestone) ? { version: milestone } : {}),
    ...(reply ? { reply } : {}),
  };
}

const commentsOf = async (issue: Issue, gh: GitHub) => (issue.comments ? gh.comments(issue.number) : []);

function stateOf(issue: Issue): IdeaState {
  // "duplicate"로 닫았는데 원래 의견을 적지 않았으면 아직 정하지 않은 것으로 본다 (거절로 알리지 않는다)
  if (issue.state === "closed" && issue.state_reason !== "duplicate") return issue.state_reason === "not_planned" ? "declined" : "done";
  return issue.labels?.some((l) => l.name === PLANNED_LABEL) ? "planned" : "reviewing";
}

/** 맨 마지막 "답:" 댓글. */
function replyIn(comments: string[]): string | undefined {
  const last = comments.map((c) => /^\s*답\s*[:：]\s*([\s\S]+)$/.exec(c)?.[1].trim()).findLast((r) => r);
  // AI가 대신 쓴 댓글 끝에 붙는 "Generated by …" 꼬리말은 보낸 사람에게 보이지 않는다
  return last?.replace(/\s*\n-{3,}\s*\n_Generated by [^\n]*_\s*$/, "").slice(0, IDEA_LIMITS.reply);
}
