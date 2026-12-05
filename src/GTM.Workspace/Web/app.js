import { translate } from "./locale.js";
const $ = (s) => document.querySelector(s),
  main = $("#main"),
  dialog = $("#dialog");
const startPage = new URLSearchParams(location.search).get("page") === "settings" ? "settings" : "today";
const session = location.hash.slice(1) || sessionStorage.gtmSession;
if (session) {
  sessionStorage.gtmSession = session;
  history.replaceState(null, "", "/");
}
const esc = (v) =>
  String(v ?? "").replace(
    /[&<>"']/g,
    (c) =>
      ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[
        c
      ],
  );
const groups = [
  ["ops", "today", "overview", "timeline"],
  ["manage", "tasks", "history"],
  ["system", "settings"],
];
const paths = {
  collapse: "M3 4h18v16H3z M9 4v16 M16 9l-3 3 3 3",
  full: "M3 9V3h6 M15 3h6v6 M21 15v6h-6 M9 21H3v-6",
  overview: "M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z",
  today: "M4 5h16v16H4z M4 10h16 M8 3v4 M16 3v4 M8 15l2 2 5-5",
  timeline: "M3 4v16h18 M7 7h6 M10 12h9 M6 16h5",
  tasks: "M7 4h13v17H4V4h3 M8 3h8v4H8z M8 11h8 M8 15h6",
  history: "M3 11a9 9 0 1 1 2 7 M3 5v6h6 M12 7v6l4 2",
  settings: "M4 7h16 M4 17h16 M8 4v6 M16 14v6",
  quit: "M10 4H4v16h6 M10 12h11 M17 8l4 4-4 4",
  alerts: "M5 16h14l-2-3V9a5 5 0 0 0-10 0v4z M10 19a2 2 0 0 0 4 0",
  demo: "M9 3h6 M10 3v6L4 19q0 2 2 2h12q2 0 2-2L14 9V3 M8 15h8",
  close: "M6 6l12 12 M6 18 18 6",
};
const icon = (k) =>
  `<svg aria-hidden="true" class="icon" viewBox="0 0 24 24"><path d="${paths[k] || paths.tasks}"/></svg>`;
let data,
  version = "",
  page = startPage,
  anchor = "",
  preset = "week",
  scope = "week",
  from = "",
  to = "",
  lang = "vi",
  healthy = true,
  online = true,
  closed = false,
  clockOffset = 0,
  clockStart = performance.now(),
  lastSignature = "",
  refreshAgain = false;
const now = () => clockOffset + performance.now() - clockStart,
  tr = (k) => (translate(k, lang) === k ? esc(k) : translate(k, lang)),
  loc = () => ({ vi: "vi-VN", en: "en-GB", zh: "zh-CN" })[lang];
const iso = (n) => new Date(n + 7 * 3600000).toISOString().slice(0, 10),
  dayMs = 86400000,
  midnight = (d) => Date.parse(d + "T00:00:00+07:00"),
  dayAdd = (d, n) => iso(midnight(d) + n * dayMs);
const formats = new Map();
function pretty(n, options) {
  const key = lang + JSON.stringify(options);
  if (!formats.has(key))
    formats.set(
      key,
      new Intl.DateTimeFormat(loc(), {
        timeZone: "Asia/Ho_Chi_Minh",
        ...options,
      }),
    );
  return formats.get(key).format(n);
}
const date = (d) =>
    d
      ? pretty(midnight(d), {
          day: "2-digit",
          month: "2-digit",
          year: "numeric",
        })
      : "—",
  time = (n) =>
    n == null
      ? "—"
      : pretty(n, { hour: "2-digit", minute: "2-digit", hourCycle: "h23" }),
  stamp = (n) => (n == null ? "—" : date(iso(n)) + " " + time(n));
const name = (o) =>
  (lang === "en"
    ? o.en || o.english
    : lang === "zh"
      ? o.zh || o.chinese
      : "") || o.name;
const person = (code) =>
    data.people.find((p) => p.code === code)?.name || code || "—",
  codeLabel = (c) => (c ? (person(c) === c ? c : person(c) + " · " + c) : "—");
function bounds(d, mode) {
  const a = new Date(d + "T00:00:00Z"),
    y = a.getUTCFullYear(),
    m = a.getUTCMonth(),
    first = (n) => new Date(Date.UTC(y, n, 1)).toISOString().slice(0, 10);
  if (mode === "day") return [d, d];
  if (mode === "week") {
    const s = dayAdd(d, -((a.getUTCDay() + 6) % 7));
    return [s, dayAdd(s, 6)];
  }
  const month = mode === "quarter" ? Math.floor(m / 3) * 3 : m;
  return [
    first(month),
    dayAdd(first(month + (mode === "quarter" ? 3 : 1)), -1),
  ];
}
function advancePeriod(sign) {
  if (scope === "week") anchor = dayAdd(anchor, sign * 7);
  else {
    const d = new Date(bounds(anchor, scope)[0] + "T00:00:00Z");
    d.setUTCMonth(d.getUTCMonth() + sign * (scope === "month" ? 1 : 3));
    anchor = d.toISOString().slice(0, 10);
  }
}
function status(o, at = now()) {
  if (o.finished != null && o.finished <= at)
    return o.due != null && o.finished > o.due ? "late" : "done";
  if (o.due != null && at > o.due) return "overdue";
  if (at >= o.at) return "due";
  return o.at - at <= Number(data.prefs.advance || 10) * 60000
    ? "soon"
    : "future";
}
const mark = {
    done: "✓",
    late: "✓!",
    overdue: "!",
    due: "●",
    soon: "◷",
    future: "○",
  },
  badge = (o) =>
    `<span class="badge ${status(o)}">${mark[status(o)]} ${tr(status(o))}</span>`;
const periodRows = (a, b) =>
  data.occurrences.filter((o) => o.date >= a && o.date <= b);
const button = (action, label, cls = "", value = "", extra = "") =>
    `<button type="button" class="${cls}" data-action="${action}" data-value="${esc(value)}" ${extra}>${label}</button>`,
  btn = (action, key, cls = "", value = "") =>
    button(action, tr(key), cls, value);
const option = (v, label, chosen) =>
  `<option value="${esc(v)}"${String(v) === String(chosen) ? " selected" : ""}>${esc(label)}</option>`;
const select = (id, key, values, chosen, labels = tr) =>
  `<label>${tr(key)}<select id="${id}">${values.map((v) => option(v, labels(v), chosen)).join("")}</select></label>`;
const panel = (label, inner, right = "") =>
  `<section class="panel"><div class="panelhead"><h2>${tr(label)}</h2>${right}</div>${inner}</section>`;
const title = (key, sub = "", right = "") =>
    `<div class="titleline"><div><h1>${tr(key)}</h1>${sub ? `<p class="subtitle">${sub}</p>` : ""}</div>${right}</div>`,
  empty = () => `<div class="empty">${tr("empty")}</div>`;
const table = (headers, rows) =>
  rows.length
    ? `<div class="tablewrap"><table><thead><tr>${headers.map((k) => `<th>${tr(k)}</th>`).join("")}</tr></thead><tbody>${rows.map((cells) => `<tr>${cells.map((cell, i) => `<td${i === 0 ? ' class="title"' : ""}>${cell}</td>`).join("")}</tr>`).join("")}</tbody></table></div>`
    : empty();
const filters = {},
  filter = () =>
    (filters[page] ??= {
      search: "",
      owner: "",
      performer: "",
      cycle: "",
      state: "",
      shift: "",
      dept: "",
      job: "",
      active: "",
      fileflag: "",
    });
let groupOrder = "group";
let breakdown = "date",
  historyOrder = "newer",
  more = false,
  drillRows = [],
  fileSelection = [],
  attempt = "",
  edited = null,
  managerUntil = 0,
  toastTimer;
async function api(path, options = {}) {
  const r = await fetch("/api/" + path, {
    ...options,
    headers: { "X-GTM-Session": session || "", ...options.headers },
  });
  if (!r.ok) {
    let b = {};
    try {
      b = await r.json();
    } catch {}
    throw Error(b.error || (r.status === 403 ? "loadError" : "storage"));
  }
  return r;
}
async function command(kind, fields = {}) {
  return (
    await api("action", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ kind, ...fields }),
    })
  ).json();
}
function errorText(e) {
  const k =
    {
      pin: "pinError",
      pinlength: "pinError",
      files: "noFile",
      extension: "badFile",
      empty: "badFile",
      note: "needNote",
      deadline: "timeError",
      time: "timeError",
      shift: "timeError",
      effective: "timeError",
      name: "nameError",
      future: "future",
      reason: "needNote",
      pending: "waiting",
    }[e.message] || e.message;
  return tr(k) === k ? tr("storage") : tr(k);
}
function toast(message) {
  $("#toast").textContent = message;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => ($("#toast").textContent = ""), 4500);
}
function setTheme() {
  document.documentElement.classList.toggle(
    "light",
    data.prefs.theme === "Light" ||
      (data.prefs.theme === "Windows" &&
        matchMedia("(prefers-color-scheme: light)").matches),
  );
  document.body.classList.toggle("large-type", data.prefs.size === "large");
  document.body.classList.toggle("compact", data.prefs.density === "compact");
  document.documentElement.lang = lang === "zh" ? "zh-CN" : lang;
}
function nav() {
  $("nav").innerHTML = groups
    .map(
      ([group, ...items]) =>
        `<h2>${tr(group)}</h2>${items.map((k) => button("page", icon(k) + "<span>" + tr(k) + "</span>", "nav " + (k === page ? "active" : ""), k, `title="${tr(k)}" aria-label="${tr(k)}" ${k === page ? 'aria-current="page"' : ""}`)).join("")}`,
    )
    .join("");
  $("#sidefoot").innerHTML =
    (data.demo
      ? button(
          "demo",
          icon("demo") + "<span>" + tr("demo") + "</span>",
          "nav",
          "",
          'aria-label="DEMO"',
        )
      : "") +
    button(
      "quit",
      icon("quit") + "<span>" + tr("quit") + "</span>",
      "nav",
      "",
      `aria-label="${tr("quit")}"`,
    );
  const collapsed = document.body.classList.contains("collapsed");
  $("#breadcrumbs").innerHTML =
    button(
      "collapse",
      icon("collapse"),
      "iconbtn plain",
      "",
      'aria-label="' +
        tr(collapsed ? "expand" : "collapse") +
        '" title="' +
        tr(collapsed ? "expand" : "collapse") +
        '"',
    ) +
    "<span>" +
    tr(groups.find((g) => g.includes(page))[0]) +
    " / " +
    tr(page) +
    "</span>";
  $("#sidefoot").insertAdjacentHTML(
    "afterbegin",
    button(
      "full",
      icon("full") + "<span>" + tr("full") + "</span>",
      "nav",
      "",
      'aria-label="' + tr("full") + '"',
    ),
  );
}
let lampOn = false;
let previousAlerts = null;
let newAlerts = [];
function updateBanner() {
  const due = data.occurrences.filter((o) => !o.finished && o.at <= now());
  const current = new Set(due.map((o) => o.id));
  newAlerts = newAlerts.filter((id) => current.has(id));
  if (previousAlerts)
    newAlerts.push(
      ...due.filter((o) => !previousAlerts.has(o.id)).map((o) => o.id),
    );
  previousAlerts = current;
  const latest = newAlerts.length && due.find((o) => o.id === newAlerts.at(-1));
  const html = latest
    ? badge(latest) +
      "<strong>" +
      esc(name(latest)) +
      "</strong>" +
      openRow(latest) +
      button(
        "dismissAlert",
        icon("close"),
        "iconbtn",
        "",
        'aria-label="' + tr("close") + '"',
      )
    : "";
  const banner = $("#alertbanner");
  if (banner.dataset.content !== html) {
    banner.innerHTML = html;
    banner.dataset.content = html;
  }
}
function health() {
  updateBanner();
  const count = data.occurrences.filter(
      (o) => o.finished == null && o.at <= now(),
    ).length,
    indicator = (label, cls) =>
      `<span class="signal ${cls}"><i class="dot"></i>${label}</span>`;
  const html =
    (data.demo ? '<b class="badge demo">DEMO</b>' : "") +
    indicator(
      tr(online && healthy ? "track" : "offline"),
      online && healthy ? "ok" : "bad",
    ) +
    button(
      "page",
      indicator(
        "Excel · " +
          tr(
            data.syncError ? "syncError" : data.pending ? "waiting" : "synced",
          ),
        data.syncError ? "bad" : data.pending ? "warn" : "ok",
      ),
      "signal",
      "settings",
    ) +
    button(
      "page",
      indicator(
        "USB · " +
          tr(data.simulated ? (lampOn ? "lampOn" : "lampOff") : "disconnected"),
        data.simulated ? "warn" : "muted",
      ),
      "signal",
      "settings",
    ) +
    button(
      "alerts",
      icon("alerts") + " " + tr("alerts") + " · " + count,
      "alert-count " + (count ? "bad" : "muted"),
    );
  if ($("#health").dataset.content !== html) {
    $("#health").innerHTML = html;
    $("#health").dataset.content = html;
  }
}
function applyFilters(rows, at = now()) {
  const f = filter(),
    q = f.search.trim().toLocaleLowerCase();
  return rows.filter(
    (o) =>
      (!q ||
        (
          name(o) +
          " " +
          o.task +
          " " +
          o.owner +
          " " +
          person(o.owner) +
          " " +
          (o.note || "")
        )
          .toLocaleLowerCase()
          .includes(q)) &&
      (!f.owner || o.owner === f.owner) &&
      (!f.performer || o.performer === f.performer) &&
      (!f.cycle || o.cycle === f.cycle) &&
      (!f.state || status(o, at) === f.state) &&
      (!f.shift || o.shift === f.shift) &&
      (!f.dept || o.department === f.dept) &&
      (!f.job || o.task === f.job) &&
      (!f.fileflag ||
        Boolean(o.attachmentCount) === (f.fileflag === "withFiles")),
  );
}
function filterControls(keys) {
  const f = filter(),
    fields = {
      owner: [data.people.map((x) => x.code), codeLabel],
      performer: [data.people.map((x) => x.code), codeLabel],
      cycle: [["D", "W", "M", "Q", "ONCE"], tr],
      state: [Object.keys(mark), tr],
      shift: [["DAY", "NIGHT"], tr],
      dept: [
        [...new Set(data.occurrences.map((o) => o.department).filter(Boolean))],
        (x) => x,
      ],
      job: [
        data.jobs.map((j) => j.id),
        (id) => name(data.jobs.find((j) => j.id === id)),
      ],
      fileflag: [["withFiles", "withoutFiles"], tr],
      active: [["active", "inactive"], tr],
    };
  return (
    `<label>${tr("search")}<input id="q" type="search" value="${esc(f.search)}" placeholder="${tr("job")} · ID"></label>` +
    keys
      .map((k) => {
        const [vals, fn] = fields[k];
        return select("f-" + k, k, ["", ...vals], f[k], (x) =>
          x ? fn(x) : tr("all"),
        );
      })
      .join("") +
    btn("clear", "clear", "plain")
  );
}
const segments = (action, keys, selected) =>
  `<div class="segments">${keys.map((k) => btn(action, k, k === selected ? "on" : "", k)).join("")}</div>`;
const dateField = (id, key, value) =>
  `<label>${tr(key)}<span class="datecontrol"><input type="date" id="${id}" value="${value}"><span aria-hidden="true">${value ? date(value) : "—"}</span></span></label>`;
function compute(rows, at) {
  const started = rows.filter((o) => o.at <= at),
    done = started.filter((o) => o.finished != null && o.finished <= at),
    pending = started.filter((o) => o.finished == null || o.finished > at),
    withDue = done.filter((o) => o.due != null),
    met = withDue.filter((o) => o.finished <= o.due);
  return {
    planned: [rows],
    started: [started],
    completion: [done, started.length],
    ontime: [met, withDue.length],
    pending: [pending],
    overdueOpen: [pending.filter((o) => o.due != null && o.due < at)],
  };
}
const rate = (n, d) =>
    d
      ? new Intl.NumberFormat(loc(), { maximumFractionDigits: 1 }).format(
          (100 * n) / d,
        ) + "%"
      : "—",
  value = ([a, d]) => (d === undefined ? String(a.length) : rate(a.length, d));
const groupBy = (rows, key) => {
  const m = new Map();
  for (const o of rows) {
    const k = key(o);
    if (!m.has(k)) m.set(k, []);
    m.get(k).push(o);
  }
  return [...m.entries()];
};
const openRow = (o) =>
  btn(
    "detail",
    o.finished == null && o.at <= now() ? "submit" : "detail",
    "link",
    o.id,
  );
function rowsTable(rows) {
  return table(
    ["job", "schedule", "owner", "deadline", "state", "files", ""],
    rows.map((o) => [
      esc(name(o)),
      stamp(o.at),
      esc(person(o.owner)),
      stamp(o.due),
      badge(o),
      tr(o.files ? "required" : "optional"),
      openRow(o),
    ]),
  );
}
function drill(key, items) {
  drillRows = items;
  modal(
    tr(key),
    rowsTable(items),
    (btn("export", "export") + btn("xlsx", "XLSX")) + btn("close", "close"),
  );
}
let metricRows = {},
  buckets = [],
  rankRows = [];
function overview() {
  const cutoff = now(),
    rows = applyFilters(periodRows(from, to)),
    length = Math.round((midnight(to) - midnight(from)) / dayMs) + 1,
    prevFrom = dayAdd(from, -length),
    prevTo = dayAdd(from, -1);
  const prevAt =
      iso(cutoff) >= from && iso(cutoff) <= to
        ? cutoff - length * dayMs
        : cutoff,
    prev = compute(applyFilters(periodRows(prevFrom, prevTo), prevAt), prevAt),
    m = compute(rows, cutoff);
  metricRows = m;
  const cards = Object.entries(m)
    .map(([k, [items, d]]) => {
      const [old, base] = prev[k],
        delta =
          d === undefined
            ? items.length - old.length
            : d && base
              ? Math.round((items.length / d - old.length / base) * 1000) / 10
              : null;
      return button(
        "metric",
        `<small>${tr(k)}</small><strong class="${{ pending: "warn", overdueOpen: "bad", completion: "ok" }[k] || ""}">${value(m[k])}</strong><span>${d === 0 ? tr("noRate") + " · " : d !== undefined ? items.length + " / " + d + " · " : ""}${delta === null ? "—" : (delta > 0 ? "+" : "") + delta + (d === undefined ? "" : " " + tr("pp"))}</span>`,
        "kpi",
        k,
        `title="${tr(k + "Tip")} · ${tr("versus")} ${date(prevFrom)}–${date(prevTo)}"`,
      );
    })
    .join("");
  const step = Math.max(1, Math.ceil(length / 14)),
    bars = [];
  for (let i = 0; i < length; i += step) {
    const a = dayAdd(from, i),
      b = dayAdd(from, Math.min(i + step - 1, length - 1)),
      chunk = rows.filter((o) => o.date >= a && o.date <= b);
    bars.push({
      a,
      b,
      n: chunk.length,
      done: chunk.filter((o) => o.finished != null && o.finished <= cutoff)
        .length,
    });
  }
  const max = Math.max(1, ...bars.map((b) => b.n));
  const chart = `<div class="chart">${bars.map((b) => `<div class="column" title="${date(b.a)}–${date(b.b)} · ${b.done}/${b.n}"><div class="barplot"><i style="background:var(--bar);height:${(100 * b.n) / max}%"></i><i style="background:var(--green);height:${(100 * b.done) / max}%"></i></div><small>${b.a.slice(8)}/${b.a.slice(5, 7)}</small></div>`).join("")}</div>`;
  rankRows = groupBy(m.pending[0], (o) => o.owner)
    .sort((a, b) => b[1].length - a[1].length)
    .slice(0, 5);
  const ranks = rankRows.length
    ? `<div class="ranks">${rankRows.map(([code, items], i) => button("rank", `<span>${esc(person(code))}</span><span class="track"><i style="width:${(100 * items.length) / rankRows[0][1].length}%"></i></span><b>${items.length}</b>`, "rank", i)).join("")}</div>`
    : empty();
  buckets = groupBy(
    rows,
    (o) =>
      ({
        date: o.date,
        job: o.task,
        owner: o.owner,
        performer: o.performer || "—",
        shift: o.shift,
      })[breakdown],
  ).sort((a, b) => String(a[0]).localeCompare(String(b[0])));
  if (groupOrder !== "group") {
    const counts = new Map(
      buckets.map(([key, items]) => [
        key,
        compute(items, cutoff)[groupOrder][0].length,
      ]),
    );
    buckets.sort((a, b) => counts.get(b[0]) - counts.get(a[0]));
  }
  const breakdownRows = buckets.map(([k, items], i) => {
    const g = compute(items, cutoff);
    return [
      button(
        "bucket",
        esc(
          breakdown === "date"
            ? date(k)
            : breakdown === "job"
              ? name(items[0])
              : breakdown === "shift"
                ? tr(k)
                : person(k),
        ),
        "link",
        i,
      ),
      ...[
        "planned",
        "started",
        "completion",
        "pending",
        "overdueOpen",
        "ontime",
      ].map((key) => value(g[key])),
    ];
  });
  const seconds = m.completion[0]
    .map((o) => (o.finished - o.at) / 1000)
    .filter((n) => n >= 0)
    .sort((a, b) => a - b);
  const quantile = (p) => {
    if (!seconds.length) return "—";
    const pos = (seconds.length - 1) * p,
      i = Math.floor(pos);
    return duration(
      (seconds[i] + (seconds[Math.ceil(pos)] - seconds[i]) * (pos - i)) * 1000,
    );
  };
  return (
    title(
      "overview",
      date(from) + " – " + date(to) + " · " + rows.length + " " + tr("records"),
      segments("preset", ["day", "week", "month", "quarter", "custom"], preset),
    ) +
    `<section class="panel toolbar">${preset === "custom" ? dateField("from", "from", from) + dateField("to", "to", to) : ""}${filterControls(more ? ["owner", "shift", "performer", "cycle", "state", "dept", "job"] : ["owner", "shift"])}${btn("more", "detailsFilter", "plain")}</section><div class="kpis">${cards}</div><div class="split">${panel(step > 1 ? "trendPeriod" : "trend", chart, `<div class="legend"><span><i style="background:var(--bar)"></i>${tr("planned")}</span><span><i style="background:var(--green)"></i>${tr("done")}</span></div>`)}${panel("ranks", ranks)}</div>` +
    panel(
      "breakdown",
      table(
        [
          breakdown,
          "planned",
          "started",
          "completion",
          "pending",
          "overdueOpen",
          "ontime",
        ],
        breakdownRows,
      ),
      '<div class="row">' +
        select(
          "group",
          "group",
          ["date", "job", "owner", "performer", "shift"],
          breakdown,
        ) +
        select(
          "grouporder",
          "order",
          ["group", "planned", "pending", "overdueOpen"],
          groupOrder,
        ) +
        "</div>",
    ) +
    `<div class="meta">${tr("duration")} · ${tr("median")} ${quantile(0.5)} · P90 ${quantile(0.9)} &nbsp; | &nbsp; ${tr("versus")} ${date(prevFrom)} – ${date(prevTo)}</div>`
  );
}
function duration(ms) {
  const m = Math.max(0, Math.floor(ms / 60000));
  return m >= 60
    ? Math.floor(m / 60) +
        " " +
        tr("hours") +
        " " +
        String(m % 60).padStart(2, "0") +
        " " +
        tr("minutes")
    : m + " " + tr("minutes");
}
function alertRows(rows) {
  return rows.length
    ? `<div class="alertrows">${rows.map((o) => `<div class="alertrow"><div><strong>${esc(name(o))}</strong><small class="meta">${stamp(o.at)} · ${esc(person(o.owner))} · ${tr("deadline")} ${time(o.due)} · ${tr(o.files ? "required" : "optional")}</small></div><div class="row">${badge(o)}<small class="meta">${duration(now() - (status(o) === "overdue" ? o.due : o.at))}</small>${openRow(o)}</div></div>`).join("")}</div>`
    : empty();
}
function today() {
  const d = iso(now()),
    rows = data.occurrences
      .filter((o) => iso(o.at) === d)
      .sort((a, b) => a.at - b.at),
    done = rows.filter((o) => o.finished != null).length,
    next = rows.find((o) => o.at > now() && o.finished == null),
    overdue = rows.filter((o) => status(o) === "overdue").length,
    waiting = rows.filter((o) => o.at <= now() && !o.finished),
    old = data.occurrences
      .filter((o) => !o.finished && iso(o.at) < d)
      .sort((a, b) => a.at - b.at);
  const progress = `<div class="watch-body">
    <div class="watch-count"><strong>${done}</strong><span>/ ${rows.length}</span></div>
    <div class="watch-caption">${tr("done")}</div>
    <progress aria-label="${tr("progress")}" max="${rows.length || 1}" value="${done}"></progress>
    <div class="watch-stats"><span>${tr("pending")} <b>${waiting.length}</b></span><span>${tr("overdue")} <b class="${overdue ? "overdue" : ""}">${overdue}</b></span></div>
  </div>`;
  const nextOutput = next && ((lang === "en" ? next.enOutput : lang === "zh" ? next.zhOutput : "") || next.output);
  const upcoming = next ? `<div class="watch-body">
    <span class="watch-caption">${tr("timeLeft")}</span>
    <strong id="countdown" class="watch-timer" data-at="${next.at}" aria-label="${tr("timeLeft")}"></strong>
    <h3 class="watch-name">${esc(name(next))}</h3>
    <div class="watch-caption">${time(next.at)} · ${esc(person(next.owner))}</div>
    <div class="watch-foot"><span>${nextOutput ? esc(nextOutput) + " · " : ""}${tr(next.files ? "required" : "optional")}</span> ${openRow(next)}</div></div>`
    : `<div class="watch-body watch-empty"><h3>${tr("noNext")}</h3>${!rows.length ? btn("add", "add", "primary") : ""}</div>`;
  return (
    title("today", date(d), `<span class="watch-local">${tr("clock")} <b id="liveclock">${time(now())}</b></span>`) +
    `<div class="hero">${panel("progress", progress)}${panel("next", upcoming)}</div>` +
    panel("openAlerts", alertRows(waiting)) +
    panel("daily", rowsTable(rows)) +
    (old.length
      ? panel("backlog", alertRows(old), `<b class="badge">${old.length}</b>`)
      : "")
  );
}

function timeline() {
  const [a, b] = bounds(anchor, scope),
    days = [];
  for (let d = a; d <= b; d = dayAdd(d, 1)) days.push(d);
  const groups = groupBy(days, (d) =>
    scope === "quarter" ? d.slice(0, 7) : bounds(d, "week")[0],
  );
  const today = iso(now()),
    rows = applyFilters(
      data.occurrences.filter((o) => iso(o.at) >= a && iso(o.at) <= b),
    ),
    g = groupBy(rows, (o) => o.task + "|" + o.shift);
  const matrix = `<div class="tablewrap matrixwrap"><table class="matrix"><thead><tr><th rowspan="2" class="identity">${tr("job")} / ${tr("owner")}</th>${groups.map(([key, dd]) => `<th colspan="${dd.length}">${scope === "quarter" ? pretty(midnight(dd[0]), { month: "long", year: "numeric" }) : date(dd[0]) + " – " + date(dd.at(-1))}</th>`).join("")}</tr><tr>${days.map((d) => `<th class="${d === today ? "today" : ""}">${pretty(midnight(d), { weekday: "short" })}<br>${Number(d.slice(8))}</th>`).join("")}</tr></thead><tbody>${g
    .map(([, items]) => {
      const o = items[0],
        by = new Map(groupBy(items, (i) => iso(i.at)));
      return `<tr><td class="identity"><b>${esc(name(o))}</b><small>${esc(person(o.owner))} · ${tr(o.cycle)} · ${time(o.at)} · ${tr(o.shift)}</small></td>${days
        .map((d) => {
          const c = by.get(d);
          return `<td class="${d === today ? "today" : ""}">${c ? c.map((c) => button("detail", mark[status(c)], "cell " + status(c), c.id, `aria-label="${esc(name(c))} · ${date(d)} · ${tr(status(c))}" title="${tr(status(c))} · ${time(c.at)}"`)).join("") : ""}</td>`;
        })
        .join("")}</tr>`;
    })
    .join("")}</tbody></table></div>`;
  return (
    title(
      "timeline",
      date(a) + " – " + date(b),
      segments("scope", ["week", "month", "quarter"], scope),
    ) +
    `<div class="panel toolbar">${button("prev", "‹", "iconbtn", "", `aria-label="${tr("prev")}"`)}${dateField("anchor", "date", anchor)}${button("nextPeriod", "›", "iconbtn", "", `aria-label="${tr("nextPeriod")}"`)}${btn("current", "current")}${filterControls(["owner", "cycle", "state", "shift"])}</div><div class="panel">${matrix}${g.length ? "" : empty()}<div class="inset legend">${Object.entries(
      mark,
    )
      .map(([k, v]) => `<span class="${k}">${v} ${tr(k)}</span>`)
      .join("")}</div></div>`
  );
}
let lastMatrixKey = "";
let taskOrder = "name",
  historyFrom = "",
  historyTo = "";
function tasks() {
  const f = filter(),
    q = f.search.toLowerCase(),
    jobs = data.jobs
      .filter(
        (j) =>
          (name(j) + " " + j.id + " " + codeLabel(j.owner))
            .toLowerCase()
            .includes(q) &&
          (!f.active || (j.active === "YES") === (f.active === "active")) &&
          (!f.owner || j.owner === f.owner) &&
          (!f.cycle || j.cycle === f.cycle),
      )
      .sort((a, b) =>
        String(taskOrder === "name" ? name(a) : a[taskOrder]).localeCompare(
          String(taskOrder === "name" ? name(b) : b[taskOrder]),
          loc(),
        ),
      );
  return (
    title(
      "tasks",
      jobs.length + " " + tr("job").toLowerCase(),
      button("add", "+ " + tr("add"), "primary"),
    ) +
    `<div class="panel toolbar">${filterControls(["owner", "cycle", "active"])}${select("taskorder", "order", ["name", "id", "time"], taskOrder, (k) => tr(k === "time" ? "schedule" : k))}</div>` +
    `<div class="panel">${table(
      ["job", "owner", "cycle", "schedule", "deadline", "files", "state", ""],
      jobs.map((j) => [
        `<strong>${esc(name(j))}</strong><br><small class="meta">${esc(j.id)}</small>`,
        esc(person(j.owner)),
        tr(j.cycle) || "—",
        esc(j.time) || "—",
        esc(j.due) || "—",
        tr(j.files === "YES" ? "required" : "optional"),
        data.pendingTasks.includes(j.id)
          ? tr("waiting")
          : `<span class="badge ${j.active === "YES" ? "ok" : "muted"}">${tr(j.active === "YES" ? "active" : "inactive")}</span>`,
        btn("edit", "edit", "link", j.id) +
          btn(
            "toggle",
            j.active === "YES" ? "disable" : "enable",
            "link",
            j.id,
          ),
      ]),
    )}</div>`
  );
}
function historyView() {
  const rows = applyFilters(
    data.occurrences.filter(
      (o) =>
        o.finished != null &&
        (!historyFrom || o.date >= historyFrom) &&
        (!historyTo || o.date <= historyTo),
    ),
  ).sort((a, b) =>
    historyOrder === "older"
      ? a.finished - b.finished
      : b.finished - a.finished,
  );
  drillRows = rows;
  return (
    title(
      "history",
      rows.length + " " + tr("records"),
      btn("legacy", "legacy") + (btn("export", "export") + btn("xlsx", "XLSX")),
    ) +
    `<div class="panel toolbar">${dateField("hfrom", "from", historyFrom)}${dateField("hto", "to", historyTo)}${filterControls(["owner", "performer", "state", "cycle", "fileflag", "job"])}${select("historyorder", "order", ["newer", "older"], historyOrder)}</div><div class="panel">${table(
      [
        "job",
        "schedule",
        "at",
        "owner",
        "performer",
        "state",
        "files",
        "Excel",
        "",
      ],
      rows.map((o) => [
        button("detail", esc(name(o)), "link", o.id) +
          '<br><small class="meta">' +
          esc(o.task) +
          "</small>",
        stamp(o.at),
        stamp(o.finished),
        esc(person(o.owner)),
        esc(person(o.performer)),
        badge(o),
        String(o.attachmentCount),
        tr(o.pending ? "waiting" : "synced"),
        openRow(o),
      ]),
    )}</div>`
  );
}
const field = (id, key, val = "", type = "text", attrs = "") =>
  `<label class="field">${tr(key)}<input id="${id}" type="${type}" value="${esc(val)}" ${attrs}></label>`;
const fieldSelect = (id, key, values, chosen, fn = tr) =>
  `<div class="field">${select(id, key, values, chosen, fn)}</div>`;
function settings() {
  const p = data.prefs,
    info = `<div class="inset"><p>${esc(data.workbook)}</p><p class="meta">${tr("lastSync")} · ${data.lastSync ? stamp(Date.parse(data.lastSync)) : "—"}</p><p class="meta">${tr("store")} · ${esc(data.store)}</p><p class="meta">${tr(data.syncError ? "syncError" : data.pending ? "waiting" : "synced")} · ${data.pending}</p>${data.syncError ? `<details><summary>${tr("detail")}</summary><small>${esc(data.syncError)}</small></details>` : ""}<div class="actions">${btn("sync", "retry")}${btn("workbook", "download")}${btn("backup", "backup")}${btn("restore", "restore")}${btn("attachmentRoot", "store")}${data.pendingTasks.length ? btn("pendingEdits", "pendingEdits") : ""}${data.demo ? "" : btn("chooseBook", "browse")}</div></div>`;
  const toggle = (id, key) => fieldSelect("pref-" + id, key, ["ON", "OFF"], p[id] || "OFF", k => tr(k.toLowerCase()));
  const monitoring = panel("monitoring", `<div class="inset">
    ${data.windowsPower ? toggle("awake", "awake") + (data.demo ? "" : toggle("startup", "startup")) : ""}
    <div class="actions">${btn("timers", "timers")}</div><p class="meta">${tr("backgroundHelp")}</p>
  </div>`);
  const appearance = panel("appearance", `<div class="inset">
    ${fieldSelect("pref-locale", "lang", ["vi", "en", "zh"], lang, k => ({ vi: "Tiếng Việt", en: "English", zh: "简体中文" })[k])}
    ${fieldSelect("pref-theme", "theme", ["Dark", "Light", "Windows"], p.theme || "Dark")}
    ${fieldSelect("pref-density", "density", ["regular", "compact"], p.density || "regular")}
    ${fieldSelect("pref-size", "fontSize", ["standard", "large"], p.size || "standard")}
  </div>`);
  const device = panel("deviceSettings", `<div class="inset">
    <h3>LTD-1101J · ${tr(data.simulated ? "sim" : "disconnected")}</h3>
    <p class="meta">${tr("usbHint")}</p>
    ${fieldSelect("pref-usb", "simulate", ["OFF", "SIM"], p.usb || "OFF", k => tr(k === "SIM" ? "on" : "off"))}
    ${fieldSelect("pref-audio", "audio", ["ON", "OFF"], p.audio || "ON", k => tr(k.toLowerCase()))}
    ${field("advance", "advance", p.advance || 10, "number", 'min="0" max="1440"')}
    <div class="actions">${btn("advance", "save")}${btn("test", "test")}${data.simulated ? btn("testLamp", "lampTest") : ""}</div>
  </div>`);
  const plan = data.plans.at(-1);
  const station = panel("station", `<div class="inset">
    <p>${tr("people")} · ${data.people.filter(p => p.active).length}</p>
    <p>${tr("shiftPlan")} · ${plan ? esc(plan.day.slice(0, 5) + " / " + plan.night.slice(0, 5)) : "—"}</p>
    <div class="actions">${btn("employee", "people")}${btn("plan", "shiftPlan")}${btn("changePin", "changePin")}${btn("lock", "lock")}</div>
    <p class="note">${tr("recovery")}</p>
    ${data.nativeTools ? `<details><summary>${tr("native")}</summary><p>${tr("nativeHint")}</p>${btn("tools", "native")}</details>` : ""}
  </div>`);
  const demo = data.demo ? panel("demo", `<div class="inset"><p>${tr("demoHelp")}</p>${btn("demo", "demo")}</div>`) : "";
  return title("settings") + `<div class="settingsgrid">${station}${appearance}${monitoring}${device}${panel("excel", info)}${demo}</div>`;
}
function modal(heading, body, footer = btn("close", "close")) {
  dialog.dataset.mode = "";
  $("#dialogbody").innerHTML =
    `<div class="dialoghead"><h2 id="modal-title">${esc(heading)}</h2>${button("close", icon("close"), "iconbtn", "", `aria-label="${tr("close")}"`)}</div><div class="dialogcontent">${body}<p class="error" role="alert" id="err"></p></div><div class="dialogfoot">${footer}</div>`;
  dialog.setAttribute("aria-labelledby", "modal-title");
  if (!dialog.open) dialog.showModal();
  dialog.scrollTop = 0;
}
function demoMenu() {
  modal(
    tr("demo"),
    `<p>${tr("demoHelp")}</p><div class="actions">${btn("scenario", "oneAlert", "", "1")}${btn("scenario", "twoAlerts", "", "2")}${btn("pause", data.paused ? "resume" : "pause")}${btn("sample", "sample")}${btn("workbook", "excel")}${btn("reset", "reset", "danger")}</div>`,
  );
}
function facts(pairs) {
  return `<dl class="facts">${pairs.map(([k, v]) => `<div><dt>${tr(k)}</dt><dd>${v}</dd></div>`).join("")}</dl>`;
}
let detailId = "";
async function detail(id, revise = false) {
  const o = data.occurrences.find((x) => x.id === id);
  if (!o) return;
  const revisions = await (
    await api("detail/" + encodeURIComponent(id))
  ).json();
  detailId = id;
  fileSelection = [];
  attempt = crypto.randomUUID();
  const canSubmit = (!revisions.length || revise) && o.at <= now(),
    out =
      (lang === "en" ? o.enOutput : lang === "zh" ? o.zhOutput : "") ||
      o.output;
  let content = facts([
    ["id", esc(o.task)],
    ["state", badge(o)],
    ["schedule", stamp(o.at)],
    ["workingDate", date(o.date) + " · " + tr(o.shift)],
    ["deadline", stamp(o.due)],
    ["owner", esc(codeLabel(o.owner))],
    ["output", esc(out) || "—"],
  ]);
  if (revisions.length) {
    for (const r of revisions) {
      content +=
        facts([
          ["at", stamp(Date.parse(r.submitted))],
          ["performer", esc(codeLabel(r.performer))],
          ["result", tr(r.outcome === "NO_DATA" ? "noData" : "normal")],
          ["Excel", tr(o.pending ? "waiting" : "synced")],
          ["note", esc(r.note) || "—"],
          ...(r.reason ? [["reasonLabel", esc(r.reason)]] : []),
        ]) +
        r.attachments
          .map((f, i) =>
            button(
              "file",
              esc(f.name) + " · " + Math.ceil(f.size / 1024) + " KiB",
              "link",
              r.revision + "/" + i,
            ),
          )
          .join("");
    }
  }
  if (canSubmit) {
    const people = data.people.filter((p) => p.active).map((p) => p.code);
    content += `<div class="formgrid">${fieldSelect("performer", "performer", ["", ...people], revise ? revisions[0].performer : o.owner, (x) => (x ? codeLabel(x) : tr("choose")))}${fieldSelect("outcome", "result", ["COMPLETED", "NO_DATA"], revise ? revisions[0].outcome : "COMPLETED", (v) => tr(v === "NO_DATA" ? "noData" : "normal"))}<label class="field wide">${tr("note")}<textarea id="note">${revise ? esc(revisions[0].note) : ""}</textarea></label>${revise ? field("reason", "reasonLabel") : ""}</div>`;
    const upload = `<div class="files" id="drop"><label class="filepick"><span>${tr("fileDrop")}</span><input type="file" id="upload" multiple ${
      o.extensions
        ? 'accept="' +
          esc(
            o.extensions
              .split(",")
              .map((x) => "." + x.trim())
              .join(","),
          ) +
          '"'
        : ""
    }></label><div id="filelist"></div></div>`;
    content += o.files
      ? `<h3 class="sectionlabel">${tr("required")} · ${esc(o.extensions)}</h3>${upload}`
      : `<details><summary>${tr("optional")}</summary>${upload}</details>`;
  }
  modal(
    name(o),
    content,
    btn("close", "close") +
      (canSubmit ? btn("submit", revise ? "save" : "submit", "primary") : revisions.length ? btn("revise", "revise") : ""),
  );
  if (canSubmit) {
    updateFiles();
    $("#drop").ondragover = (e) => e.preventDefault();
    $("#drop").ondrop = (e) => {
      e.preventDefault();
      addFiles([...e.dataTransfer.files]);
    };
  }
}
function addFiles(files) {
  for (const f of files)
    if (
      !fileSelection.some(
        (x) =>
          x.name === f.name &&
          x.size === f.size &&
          x.lastModified === f.lastModified,
      )
    )
      fileSelection.push(f);
  updateFiles();
}
function updateFiles() {
  const o = data.occurrences.find((x) => x.id === detailId),
    allowed = o.extensions
      .toLowerCase()
      .split(",")
      .map((x) => x.trim())
      .filter(Boolean);
  $("#filelist").innerHTML = fileSelection
    .map(
      (f, i) =>
        `<div class="between"><span>${esc(f.name)} · ${Math.ceil(f.size / 1024)} KiB</span>${btn("remove", "remove", "link", i)}</div>`,
    )
    .join("");
  const bad = fileSelection.some(
      (f) =>
        !f.size ||
        (allowed.length &&
          !allowed.includes(f.name.split(".").pop().toLowerCase())),
    ),
    tooBig =
      fileSelection.reduce((sum, f) => sum + f.size, 0) >= 128 * 1024 * 1024;
  $("#err").textContent = bad ? tr("badFile") : tooBig ? tr("fileLimit") : "";
  $("[data-action=submit]").disabled =
    bad ||
    tooBig ||
    ($("#reason") && !$("#reason").value.trim()) ||
    (o.files && !fileSelection.length) ||
    !$("#performer").value ||
    ($("#outcome").value === "NO_DATA" && !$("#note").value.trim());
}
async function submit() {
  const body = new FormData();
  for (const [key, v] of Object.entries({
    id: detailId,
    attempt,
    performer: $("#performer").value,
    note: $("#note").value,
    reason: $("#reason")?.value || "",
    outcome: $("#outcome").value,
  }))
    body.append(key, v);
  for (const f of fileSelection) body.append("files", f, f.name);
  await api("submit", { method: "POST", body });
  dialog.close();
  await refresh();
  toast(
    tr(
      data.occurrences.find((o) => o.id === detailId)?.pending
        ? "savedLocal"
        : "submitted",
    ),
  );
}
async function requireManager() {
  if (Date.now() < managerUntil) return true;
  const pin = document.createElement("dialog");
  pin.setAttribute("aria-label", tr("pin"));
  document.body.append(pin);
  pin.innerHTML = `<form method="dialog"><div class="dialoghead"><h2>${tr(data.hasPin ? "pin" : "newPin")}</h2></div><div class="dialogcontent">${data.demo ? '<p class="note">' + tr("demoHelp") + "</p>" : ""}${field("authpin", "pin", "", "password", 'inputmode="numeric" autocomplete="off" maxlength="64" required')}${data.hasPin ? "" : field("repeatpin", "confirmPin", "", "password", "required")}<p class="error" role="alert"></p></div><div class="dialogfoot"><button type="button" id="backpin">${tr("close")}</button><button class="primary" type="submit">${tr("unlock")}</button></div></form>`;
  return new Promise((resolve) => {
    let ok = false;
    pin.onclose = () => {
      pin.remove();
      resolve(ok);
    };
    pin.querySelector("#backpin").onclick = () => pin.close();
    pin.querySelector("form").onsubmit = async (e) => {
      e.preventDefault();
      const button = pin.querySelector("[type=submit]");
      button.disabled = true;
      try {
        const value = pin.querySelector("#authpin").value;
        if (!data.hasPin && value !== pin.querySelector("#repeatpin").value)
          throw Error("pin");
        await command("unlock", { value });
        ok = true;
        managerUntil = Date.now() + 9 * 60000;
        pin.close();
      } catch (err) {
        pin.querySelector(".error").textContent = errorText(err);
      } finally {
        button.disabled = false;
      }
    };
    pin.showModal();
    pin.querySelector("input").focus();
  });
}
function renderRule(j) {
  const cycle = $("#cycle").value,
    weekdays = ["MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"];
  const choices = (values, chosen, label, type = "checkbox") =>
    `<div class="checks">${values.map((v) => `<label><input type="${type}" name="scheduled-day" value="${v}" ${chosen.includes(String(v)) ? "checked" : ""}>${label(v)}</label>`).join("")}</div>`;
  let html = "";
  if (cycle === "D" || cycle === "W")
    html = choices(
      weekdays,
      j.rule ? j.rule.split(",") : weekdays.slice(0, 5),
      (v) =>
        pretty(midnight(dayAdd("2026-01-05", weekdays.indexOf(v))), {
          weekday: "short",
        }),
    );
  else if (cycle === "ONCE")
    html = dateField(
      "once",
      "date",
      j.rule?.startsWith("DATE=") ? j.rule.slice(5) : iso(now()),
    );
  else {
    const days = String(j.rule || "DAY=1")
      .split("DAY=")
      .pop()
      .split(",");
    html =
      (cycle === "Q"
        ? select(
            "qmonth",
            "qmonth",
            ["1", "2", "3"],
            j.rule?.match(/MONTH=(\d)/)?.[1] || "1",
            (v) => v,
          )
        : `<label><input type="checkbox" id="lastday" ${j.rule === "LAST_DAY" ? "checked" : ""}> ${tr("lastDay")}</label>`) +
      choices(
        Array.from({ length: 31 }, (_, i) => i + 1),
        days,
        String,
        cycle === "Q" ? "radio" : "checkbox",
      );
  }
  $("#rulebox").innerHTML = html;
}
async function editJob(original, copy = false) {
  if (!(await requireManager())) return;
  edited = copy ? null : original || null;
  const j = copy ? { ...original, id: "TSK-" + crypto.randomUUID().slice(0, 8).toUpperCase(), active: "NO" } : original || {
    id: "TSK-" + crypto.randomUUID().slice(0, 8).toUpperCase(),
    name: "",
    cycle: "D",
    files: "NO",
    shifts: "DAY",
    active: "NO",
  };
  const people = data.people
    .filter((x) => x.active || x.code === j.owner)
    .map((x) => x.code);
  const form = `<p class="meta">${esc(j.id)}</p>${!data.plans.length || !people.length ? `<details open class="note"><summary>${tr("station")}</summary><div class="formgrid">${people.length ? "" : field("quickcode", "code") + field("quickname", "personName") + btn("quickEmployee", "addEmployee")}${data.plans.length ? "" : field("quickday", "dayStart", "08:00", "time") + field("quicknight", "nightStart", "20:00", "time") + btn("quickPlan", "shiftPlan")}</div></details>` : ""}<div class="formgrid">${field("jobname", "name", j.name)}${fieldSelect("owner", "owner", ["", ...people], j.owner, (x) => (x ? codeLabel(x) : tr("choose")))}${fieldSelect("cycle", "cycle", ["D", "W", "M", "Q", "ONCE"], j.cycle || "D")}${fieldSelect("shift", "shift", ["DAY", "NIGHT", "DAY,NIGHT"], j.shifts || "DAY")}<div class="wide"><h3 class="sectionlabel">${tr("workdays")}</h3><div id="rulebox"></div></div>${field("schedule", "schedule", j.time || "", "time", 'step="1"')}${field("due", "deadline", j.due || "", "time", 'step="1"')}<label class="wide"><input id="offset" type="checkbox" ${j.offset === "1" ? "checked" : ""}> ${tr("nextday")}</label>${field("output", "output", j.output || "")}${fieldSelect("requirement", "files", ["NO", "YES"], j.files || "NO", (v) => tr(v === "YES" ? "required" : "optional"))}<div id="extensionbox" class="wide">${field("extensions", "formats", j.extensions || "")}</div><details class="wide"><summary>${tr("details")}</summary><div class="formgrid">${field("dept", "dept", j.department || "")}${field("description", "description", j.description || "")}${fieldSelect("priority", "priority", ["", "HIGH", "NORMAL", "LOW"], j.priority || "", k => k ? tr(k) : "—")}${field("englishDescription", "englishDescription", j.englishDescription || "")}${field("englishOutput", "englishOutput", j.englishOutput || "")}${field("chineseDescription", "chineseDescription", j.chineseDescription || "")}${field("chineseOutput", "chineseOutput", j.chineseOutput || "")}${field("reminder", "reminder", j.reminder || "")}${field("jobnote", "note", j.note || "")}${field("enName", "enName", j.english || "")}${field("zhName", "zhName", j.chinese || "")}</div></details></div>`;
  modal(
    tr(copy ? "duplicate" : original ? "edit" : "add"),
    form,
    (edited ? btn("jobHistory", "history", "", j.id) + btn("duplicate", "duplicate", "", j.id) + btn("archive", "archive", "danger", j.id) : "") + btn("close", "close") +
      (j.active !== "YES" ? btn("saveJob", "draft", "", "NO") : "") +
      btn(
        "saveJob",
        j.active === "YES" ? "save" : "saveActive",
        "primary",
        "YES",
      ),
  );
  $("#jobname").dataset.id = j.id;
  renderRule(j);
  $("#extensionbox").hidden = $("#requirement").value !== "YES";
}
async function saveJob(active) {
  const cycle = $("#cycle").value,
    days = [...document.querySelectorAll("[name=scheduled-day]:checked")].map(
      (c) => c.value,
    );
  const rule =
    cycle === "ONCE"
      ? "DATE=" + $("#once").value
      : cycle === "Q"
        ? "MONTH=" + $("#qmonth").value + ";DAY=" + days.join(",")
        : cycle === "M"
          ? $("#lastday").checked
            ? "LAST_DAY"
            : "DAY=" + days.join(",")
          : days.join(",");
  const job = {
    ...edited,
    id: $("#jobname").dataset.id,
    name: $("#jobname").value.trim(),
    owner: $("#owner").value,
    department: $("#dept").value,
    description: $("#description").value,
    priority: $("#priority").value,
    englishDescription: $("#englishDescription").value,
    englishOutput: $("#englishOutput").value,
    chineseDescription: $("#chineseDescription").value,
    chineseOutput: $("#chineseOutput").value,
    reminder: $("#reminder").value,
    cycle,
    rule,
    shifts: $("#shift").value,
    time: $("#schedule").value,
    due: $("#due").value,
    offset: $("#due").value ? ($("#offset").checked ? "1" : "0") : "",
    output: $("#output").value,
    files: $("#requirement").value,
    extensions: $("#extensions").value.trim().toUpperCase(),
    english: $("#enName").value,
    chinese: $("#zhName").value,
    note: $("#jobnote").value,
    active,
  };
  await command("job", { job, original: edited });
  dialog.close();
  await refresh();
  toast(tr(data.pendingTasks.includes(job.id) ? "waiting" : "saved"));
}

function download(blob, filename) {
  const url = URL.createObjectURL(blob),
    a = document.createElement("a");
  a.href = url;
  a.download = filename;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 30000);
}
async function getFile(path, name) {
  const response = await api(path);
  download(await response.blob(), name);
}
function exportRows() {
  const columns = [
    "id",
    "job",
    "date",
    "schedule",
    "deadline",
    "owner",
    "performer",
    "at",
    "state",
    "note",
  ];
  const quote = (v) =>
    '"' +
    String(v ?? "")
      .replace(/^[=+@\-\t\r]/, "'$&")
      .replaceAll('"', '""') +
    '"';
  const rows = drillRows.map((o) => [
    o.task,
    name(o),
    o.date,
    stamp(o.at),
    stamp(o.due),
    o.owner,
    o.performer,
    stamp(o.finished),
    tr(status(o)),
    o.note,
  ]);
  download(
    new Blob(
      [
        "\ufeff" +
          [columns.map(tr), ...rows]
            .map((row) => row.map(quote).join(","))
            .join("\r\n"),
      ],
      { type: "text/csv;charset=utf-8" },
    ),
    "GTM.csv",
  );
}
function showAlerts() {
  drillRows = data.occurrences
    .filter((o) => o.finished == null && o.at <= now())
    .sort((a, b) => a.at - b.at);
  modal(tr("openAlerts"), alertRows(drillRows), (btn("export", "export") + btn("xlsx", "XLSX")) + btn("close", "close"));
  dialog.dataset.mode = "alerts";
}
function render() {
  if (!data || closed) return;
  const focus = document.activeElement,
    focusId = main.contains(focus) ? focus.id : "",
    pos = focus?.type === "search" ? focus.selectionStart : null;
  const grid = $(".matrixwrap"),
    left = grid?.scrollLeft || 0,
    top = grid?.scrollTop || 0;
  setTheme();
  nav();
  health();
  main.innerHTML = {
    overview,
    today,
    timeline,
    tasks,
    history: historyView,
    settings,
  }[page]();
  if (focusId && document.getElementById(focusId)) {
    const el = document.getElementById(focusId);
    el.focus({ preventScroll: true });
    if (pos != null) el.setSelectionRange(pos, pos);
  }
  const matrix = $(".matrixwrap");
  if (matrix) {
    const key = scope + ":" + anchor;
    matrix.scrollLeft = left;
    matrix.scrollTop = top;
    if (key !== lastMatrixKey && scope !== "week") {
      const current = matrix.querySelector("th.today");
      if (current)
        matrix.scrollLeft = Math.max(
          0,
          current.offsetLeft - matrix.clientWidth * 0.58,
        );
    }
    lastMatrixKey = key;
  } else lastMatrixKey = "";
  if (dialog.open && dialog.dataset.mode === "alerts") showAlerts();
  updateClock();
}
function updateClock() {
  const el = $("#liveclock");
  if (el)
    el.textContent = pretty(now(), {
      hour: "2-digit",
      minute: "2-digit",
      second: "2-digit",
      hourCycle: "h23",
    });
  const next = $("#countdown");
  if (next) {
    const s = Math.max(0, Math.floor((Number(next.dataset.at) - now()) / 1000));
    next.textContent = [Math.floor(s / 3600), Math.floor(s / 60) % 60, s % 60]
      .map((x) => String(x).padStart(2, "0"))
      .join(":");
  }
}
let activeRefresh;
function refresh() {
  if (closed) return Promise.resolve();
  if (activeRefresh) {
    refreshAgain = true;
    return activeRefresh;
  }
  activeRefresh = (async () => {
    do {
      refreshAgain = false;
      try {
        const r = await api("state?version=" + version);
        clockOffset = Number(r.headers.get("X-GTM-Time"));
        clockStart = performance.now();
        lampOn = r.headers.get("X-GTM-Lamp") === "on";
        healthy = r.headers.get("X-GTM-Health") === "ok";
        online = true;
        if (r.status !== 204) {
          data = await r.json();
          version = r.headers.get("X-GTM-Version");
          lang = data.prefs.locale || "vi";
          if (!anchor) {
            anchor = iso(now());
            [from, to] = bounds(anchor, preset);
          }
          render();
        }
        if (data) health();
      } catch (e) {
        online = false;
        if (data) health();
        else main.textContent = tr("loadError");
      }
    } while (refreshAgain);
  })().finally(() => (activeRefresh = null));
  return activeRefresh;
}
let lastInput = Date.now();
for (const event of ["pointerdown", "keydown", "wheel", "pointermove"]) {
  document.addEventListener(event, () => { lastInput = Date.now(); }, { passive: true });
}
let busy = false;
async function perform(action, v, el) {
  switch (action) {
    case "collapse":
      document.body.classList.toggle("collapsed");
      sessionStorage.gtmCollapsed = document.body.classList.contains(
        "collapsed",
      )
        ? "1"
        : "0";
      nav();
      return;
    case "full":
      if (document.fullscreenElement) await document.exitFullscreen();
      else await document.documentElement.requestFullscreen();
      return;
    case "page":
      page = v;
      render();
      window.scrollTo(0, 0);
      return;
    case "dismissAlert":
      newAlerts = [];
      updateBanner();
      return;
    case "alerts":
      showAlerts();
      return;
    case "metric":
      drill(v, metricRows[v][0]);
      return;
    case "bucket":
      drill("detail", buckets[Number(v)][1]);
      return;
    case "rank":
      drill("pending", rankRows[Number(v)][1]);
      return;
    case "detail":
      await detail(v);
      return;
    case "close":
      dialog.close();
      return;
    case "submit":
      await submit();
      return;
    case "remove":
      fileSelection.splice(Number(v), 1);
      updateFiles();
      return;
    case "file": {
      const [rev, index] = v.split("/");
      const rs = await (await api("detail/" + detailId)).json();
      await getFile(
        "file/" + detailId + "/" + v,
        rs.find((r) => r.revision === Number(rev)).attachments[Number(index)]
          .name,
      );
      return;
    }
    case "export":
      exportRows();
      return;
    case "preset":
      preset = v;
      if (v !== "custom") [from, to] = bounds(iso(now()), v);
      render();
      return;
    case "more":
      more = !more;
      render();
      return;
    case "clear":
      delete filters[page];
      if (page === "history") historyFrom = historyTo = "";
      render();
      return;
    case "scope":
      scope = v;
      render();
      return;
    case "prev":
    case "nextPeriod":
    case "current":
      if (action === "current") anchor = iso(now());
      else advancePeriod(action === "prev" ? -1 : 1);
      await command("range", { value: anchor });
      await refresh();
      render();
      return;
    case "add":
    case "edit":
      await editJob(data.jobs.find((j) => j.id === v));
      return;
    case "duplicate":
      await editJob(edited, true);
      return;
    case "archive":
      modal(tr("archive"), `<strong>${esc(name(edited))}</strong><p>${tr("archiveAsk")}</p>`,
        btn("close", "close") + btn("confirmArchive", "archive", "danger"));
      return;
    case "confirmArchive":
      await command("archive", { original: edited });
      dialog.close();
      await refresh();
      return;
    case "jobHistory": {
      const entries = await (await api("job-history/" + encodeURIComponent(v))).json();
      modal(tr("history"), entries.length ? entries.map(line => "<p>" + esc(line) + "</p>").join("") : empty());
      return;
    }
    case "quickEmployee": {
      const code = $("#quickcode").value.trim();
      await command("employee", {
        employee: { code, name: $("#quickname").value.trim(), active: true },
      });
      await refresh();
      $("#owner").add(new Option(codeLabel(code), code, true, true));
      el.hidden = true;
      toast(tr("saveFirst"));
      return;
    }
    case "quickPlan":
      await command("plan", {
        plan: {
          effective: iso(now()),
          day: $("#quickday").value + ":00",
          night: $("#quicknight").value + ":00",
        },
      });
      await refresh();
      el.hidden = true;
      toast(tr("saveFirst"));
      return;
    case "saveJob":
      await saveJob(v);
      return;
    case "toggle": {
      const j = data.jobs.find((j) => j.id === v);
      if (!(await requireManager())) return;
      if (
        j.active !== "YES" &&
        (!j.owner || !j.time || !j.shifts || !j.rule || !j.files)
      ) {
        await editJob(j);
        return;
      }
      await command("job", {
        original: j,
        job: { ...j, active: j.active === "YES" ? "NO" : "YES" },
      });
      await refresh();
      toast(tr(data.pendingTasks.includes(v) ? "waiting" : "saved"));
      return;
    }
    case "demo":
      demoMenu();
      return;
    case "scenario":
      await command("demo-alert", { value: v });
      dialog.close();
      page = "today";
      await refresh();
      render();
      toast(tr(v === "2" ? "twoAlerts" : "oneAlert"));
      return;
    case "pause":
      await command("demo-pause", { value: data.paused ? "0" : "1" });
      await refresh();
      demoMenu();
      return;
    case "sample":
      await getFile("sample", "DEMO-report.txt");
      return;
    case "workbook":
      await getFile("workbook", "GTM_MASTER.xlsx");
      return;
    case "sync":
      await command("sync");
      await refresh();
      toast(tr(data.syncError ? "syncError" : "synced"));
      return;
    case "timers":
    case "restore":
    case "attachmentRoot":
    case "pendingEdits":
    case "changePin": {
      if (!(await requireManager())) return;
      const fields = {
        timers: () => field("idle", "idle", data.prefs.idle || 0, "number", 'min="0" max="1440"') +
          field("retention", "retention", data.prefs.retention || 30, "number", 'min="1" max="3650"'),
        restore: () => field("zipfile", "zipfile") + field("destination", "destination"),
        attachmentRoot: () => field("attachmentRoot", "store", data.prefs.attachmentRoot || "attachments"),
        pendingEdits: () => fieldSelect("pendingId", "job", data.pendingTasks, "", k => k),
        changePin: () => field("newPin", "newPin", "", "password") + field("confirmPin", "confirmPin", "", "password"),
      };
      modal(tr(action === "attachmentRoot" ? "store" : action), fields[action](),
        btn("close", "close") + btn("adminSave", action === "pendingEdits" ? "cancelEdit" : action === "restore" ? "restore" : "save", "primary", action));
      return;
    }
    case "adminSave":
      if (v === "timers") {
        const idle = $("#idle"), retention = $("#retention");
        if (!idle.value || !retention.value || !idle.reportValidity() || !retention.reportValidity()) return;
        await command("retention", { value: retention.value });
        await command("option", { key: "idle", value: idle.value });
      } else if (v === "restore") {
        const result = await command("restore", { value: $("#zipfile").value.trim(), key: $("#destination").value.trim() });
        modal(tr("restore"), esc(result.path));
        return;
      } else if (v === "attachmentRoot") {
        await command("attachment-root", { value: $("#attachmentRoot").value.trim() });
      } else if (v === "pendingEdits") {
        await command("cancel-edit", { value: $("#pendingId").value });
      } else if (v === "changePin") {
        if ($("#newPin").value !== $("#confirmPin").value) throw new Error("pinlength");
        await command("pin", { value: $("#newPin").value });
      }
      dialog.close();
      await refresh();
      toast(tr("saved"));
      return;
    case "lock":
      await command("lock");
      managerUntil = 0;
      toast(tr("locked"));
      return;
    case "legacy": {
      const rows = await (await api("legacy")).json();
      modal(tr("legacy"), table(["sheet","rowNumber","date","job","state"], rows.map(r =>
        [r.sheet, r.row, r.date, r.task, r.marker].map(esc))));
      return;
    }
    case "xlsx": {
      const response = await api("export", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(drillRows.map(o => o.id)) });
      download(await response.blob(), "GTM.xlsx");
      return;
    }
    case "revise":
      if (await requireManager()) await detail(detailId, true);
      return;
    case "tools":
      await command("tools");
      return;
    case "testLamp":
      await command("test-lamp");
      return;
    case "test":
      await command("test-sound");
      return;
    case "advance":
      if (!(await requireManager())) return;
      await command("option", { key: "advance", value: $("#advance").value });
      await refresh();
      toast(tr("saved"));
      return;
    case "backup":
      if (await requireManager()) {
        const r = await command("backup");
        modal(tr("backup"), esc(r.path));
      }
      return;
    case "chooseBook":
      if (await requireManager())
        modal(
          tr("browse"),
          field("bookpath", "path", data.workbook),
          btn("close", "close") + btn("saveBook", "save", "primary"),
        );
      return;
    case "saveBook":
      await command("workbook", { value: $("#bookpath").value });
      dialog.close();
      await refresh();
      return;
    case "employee":
      if (await requireManager()) {
        modal(tr("people"),
          fieldSelect("employeeList", "people", ["", ...data.people.map(p => p.code)], "", k => k ? codeLabel(k) : tr("addEmployee")) +
          field("empcode", "code") + field("empname", "personName") +
          fieldSelect("empactive", "state", ["active", "inactive"], "active"),
          btn("close", "close") + btn("saveEmployee", "save", "primary"));
      }
      return;
    case "saveEmployee":
      await command("employee", {
        employee: {
          code: $("#empcode").value.trim(),
          name: $("#empname").value.trim(),
          active: $("#empactive").value === "active",
        },
      });
      dialog.close();
      await refresh();
      return;
    case "plan":
      if (await requireManager())
        modal(
          tr("shiftPlan"),
          field(
            "effective",
            "effective",
            dayAdd(iso(now()), data.plans.length ? 1 : 0),
            "date",
          ) +
            field("dayStart", "dayStart", "08:00", "time") +
            field("nightStart", "nightStart", "20:00", "time"),
          btn("close", "close") + btn("savePlan", "save", "primary"),
        );
      return;
    case "savePlan":
      await command("plan", {
        plan: {
          effective: $("#effective").value,
          day: $("#dayStart").value + ":00",
          night: $("#nightStart").value + ":00",
        },
      });
      dialog.close();
      await refresh();
      return;
    case "quit":
    case "reset":
      modal(
        tr(action === "quit" ? "quit" : "reset"),
        esc(tr(action === "quit" ? "quitAsk" : "resetAsk")),
        btn("close", "close") +
          btn(
            "confirmquit",
            action === "quit" ? "quit" : "reset",
            "primary",
            action,
          ),
      );
      return;
    case "confirmquit":
      if (v === "reset") await command("demo-reset");
      await command("quit");
      closed = true;
      dialog.close();
      main.textContent = tr("closed");
      $("#health").replaceChildren();
      document
        .querySelectorAll("aside button")
        .forEach((b) => (b.disabled = true));
      return;
  }
}
document.addEventListener("click", async (e) => {
  const el = e.target.closest("[data-action]");
  if (!el || busy || el.disabled) return;
  busy = true;
  document.body.classList.add("working");
  el.disabled = true;
  try {
    await perform(el.dataset.action, el.dataset.value, el);
  } catch (err) {
    if (err.message === "pin") managerUntil = 0;
    if (dialog.open && $("#err")) $("#err").textContent = errorText(err);
    else toast(errorText(err));
  } finally {
    busy = false;
    document.body.classList.remove("working");
    if (el.isConnected) el.disabled = false;
    if (dialog.open && $("#upload") && el.dataset.action !== "submit")
      updateFiles();
  }
});
document.addEventListener("input", (e) => {
  if (e.target.id === "q") {
    filter().search = e.target.value;
    render();
  }
  if (["note", "reason"].includes(e.target.id)) updateFiles();
});
document.addEventListener("change", async (e) => {
  const { id, value } = e.target;
  if (e.target.closest(".datecontrol"))
    e.target.nextElementSibling.textContent = value ? date(value) : "—";
  try {
    if (id === "employeeList") {
      const person = data.people.find(p => p.code === value);
      $("#empcode").value = person?.code || "";
      $("#empcode").readOnly = !!person;
      $("#empname").value = person?.name || "";
      $("#empactive").value = person?.active === false ? "inactive" : "active";
    } else if (id.startsWith("f-")) {
      filter()[id.slice(2)] = value;
      render();
    } else if (id.startsWith("pref-")) {
      if (await requireManager()) {
        await command("option", { key: id.slice(5), value });
        await refresh();
      }
      render();
    } else if (id === "grouporder") {
      groupOrder = value;
      render();
    } else if (id === "group") {
      breakdown = value;
      render();
    } else if (id === "taskorder") {
      taskOrder = value;
      render();
    } else if (id === "historyorder") {
      historyOrder = value;
      render();
    } else if (id === "anchor" && value) {
      anchor = value;
      await command("range", { value });
      await refresh();
      render();
    } else if ((id === "from" || id === "to") && value) {
      const a = $("#from").value,
        b = $("#to").value;
      if (a && b && a <= b) {
        from = a;
        to = b;
        await command("range", { value: b });
        await refresh();
        render();
      } else toast(tr("rangeError"));
    } else if (id === "hfrom" || id === "hto") {
      if (id === "hfrom") historyFrom = value;
      else historyTo = value;
      render();
    } else if (id === "cycle") renderRule(edited || {});
    else if (id === "requirement") $("#extensionbox").hidden = value !== "YES";
    else if (id === "upload") {
      addFiles([...e.target.files]);
      e.target.value = "";
    } else if (id === "performer" || id === "outcome") updateFiles();
  } catch (err) {
    toast(errorText(err));
    if (id.startsWith("pref-")) render();
  }
});
document.addEventListener("keydown", (e) => {
  if (
    (e.ctrlKey || e.metaKey) &&
    e.key.toLowerCase() === "f" &&
    !dialog.open &&
    $("#q")
  ) {
    e.preventDefault();
    $("#q").focus();
    $("#q").select();
  }
});
matchMedia("(prefers-color-scheme: light)").addEventListener(
  "change",
  () => data && setTheme(),
);
document.body.classList.toggle(
  "collapsed",
  sessionStorage.gtmCollapsed === "1",
);
await refresh();
setInterval(() => {
  if (!closed) refresh();
}, 2200);
setInterval(() => {
  if (!data || closed) return;
  if (page !== "today" && !busy && !document.querySelector("dialog[open]") &&
      Number(data.prefs.idle) > 0 && Date.now() - lastInput >= Number(data.prefs.idle) * 60000) {
    page = "today";
    window.scrollTo(0, 0);
    render();
  }
  const signature =
    iso(now()) +
    "|" +
    data.occurrences.reduce((n, o) => {
      const k = status(o);
      return n + (k === "soon" ? 1 : k === "due" ? 3 : k === "overdue" ? 7 : 0);
    }, 0);
  if (signature !== lastSignature) {
    lastSignature = signature;
    if (page !== "settings" && page !== "tasks") render();
    else health();
  }
  updateClock();
}, 1000);
