from pathlib import Path
from playwright.sync_api import sync_playwright, expect
import time, json
import urllib.request
import io
from openpyxl import load_workbook

import argparse
import os
import shutil
import subprocess
import tempfile
from contextlib import ExitStack
from datetime import datetime, timedelta, timezone

parser = argparse.ArgumentParser(
    description="Exercise the real loopback UI in a disposable demo workspace."
)
parser.add_argument("--dotnet", default="dotnet")
parser.add_argument("--chromium", default=shutil.which("chromium"))
parser.add_argument("--screenshots", type=Path)
args = parser.parse_args()
repo = Path(__file__).resolve().parents[1]
launcher = repo / "src/GTM.Launcher/bin/Release/net10.0/GTM.dll"
run = ExitStack()
import atexit

atexit.register(run.close)
sandbox = run.enter_context(tempfile.TemporaryDirectory(prefix="gtm-ui-"))
env = dict(os.environ, GTM_DATA_DIR=sandbox)


def launch(demo=True):
    process = subprocess.Popen(
        [args.dotnet, str(launcher), *(["--demo"] if demo else []), "--headless"],
        env=env,
        stdout=subprocess.PIPE,
        text=True,
    )

    def cleanup():
        if process.poll() is None:
            process.kill()
            process.wait(timeout=10)

    run.callback(cleanup)
    link = process.stdout.readline().strip()
    assert link.startswith("http://127.0.0.1:"), "Launcher did not start"
    return process, link


process, url = launch()
base, token = url.split("/#")


def req(path, body=None):
    request = urllib.request.Request(
        base + "/api/" + path,
        data=json.dumps(body).encode() if body else None,
        headers={"X-GTM-Session": token, "Content-Type": "application/json"},
    )
    return urllib.request.urlopen(request).read()


def state():
    return json.loads(req("state"))


shots = args.screenshots
if shots:
    shots.mkdir(exist_ok=True, parents=True)
with sync_playwright() as p:
    b = p.chromium.launch(executable_path=args.chromium)
    context = b.new_context(viewport={"width": 1366, "height": 768}, accept_downloads=True)
    page = context.new_page()
    errors = []
    external = []
    context.on(
        "request",
        lambda r: (
            external.append(r.url.split("#")[0])
            if not r.url.startswith("http://127.0.0.1:")
            else None
        ),
    )
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.set_default_timeout(15000)
    page.goto(url)

    def select(k, v=None):
        s = (
            '[data-action="'
            + k
            + '"]'
            + ("" if v is None else '[data-value="' + str(v) + '"]')
        )
        return page.locator(s)

    def click(k, v=None):
        select(k, v).first.click()

    def go(v):
        page.locator('nav [data-value="' + v + '"]').click()

    def shot(n):
        if shots:
            page.screenshot(path=shots / (n + ".png"), animations="disabled")

    expect(page.locator("h1")).to_be_visible()
    expect(page.locator('nav [aria-current="page"]')).to_have_attribute("data-value", "today")
    hero = page.locator(".hero .panel")
    page.set_viewport_size({"width": 1920, "height": 1080})
    left, right = [card.bounding_box() for card in hero.all()]
    assert left["y"] == right["y"] and left["height"] >= 340
    shot("14-today-1920")
    page.set_viewport_size({"width": 430, "height": 850})
    left, right = [card.bounding_box() for card in hero.all()]
    assert right["y"] >= left["y"] + left["height"]
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    page.set_viewport_size({"width": 1366, "height": 768})
    go("overview")
    initial = state()
    if initial["prefs"]["theme"] == "Light":
        req("action", {"kind": "unlock", "value": "246810"})
        req("action", {"kind": "option", "key": "theme", "value": "Dark"})
        page.wait_for_timeout(2700)
    shot("01-overview-dark")
    click("metric", "completion")
    timezone_vn = timezone(timedelta(hours=7))
    local_date = datetime.now(timezone_vn).date()
    monday = local_date - timedelta(days=local_date.weekday())
    selected = [
        o
        for o in initial["occurrences"]
        if monday.isoformat() <= o["date"] <= (monday + timedelta(days=6)).isoformat()
    ]
    completed = [
        o
        for o in selected
        if o["finished"] is not None and o["finished"] <= time.time() * 1000
    ]
    assert all(
        o["finished"] is None or o["finished"] <= time.time() * 1000
        for o in initial["occurrences"]
    )
    expect(page.locator("dialog")).to_be_visible()
    actual = page.locator("dialog tbody tr").count()
    assert actual == len(completed), (
        actual,
        len(completed),
        str(monday),
        page.locator(".subtitle").inner_text(),
        select("metric", "completion").inner_text(),
    )

    click("close")
    go("settings")
    page.select_option("#pref-theme", "Light")
    page.locator("#authpin").fill("246810")
    page.locator("#authpin").press("Enter")
    expect(page.locator("html")).to_have_class("light")
    go("overview")
    shot("02-overview-light")
    go("settings")
    page.select_option("#pref-theme", "Dark")
    expect(page.locator("html")).not_to_have_class("light")
    shot("11-settings")
    click("timers")
    page.locator("#retention").fill("45")
    click("adminSave", "timers")
    expect(page.locator("#dialog")).not_to_be_visible()
    assert state()["prefs"]["retention"] == "45"
    click("employee")
    page.select_option("#employeeList", "DEMO01")
    expect(page.locator("#empname")).not_to_be_empty()
    assert page.locator("#empcode").evaluate("el => el.readOnly")
    click("close")
    page.select_option("#pref-usb", "SIM")
    expect(select("testLamp")).to_be_visible()
    click("demo")
    shot("12-demo")
    before = {o["id"] for o in state()["occurrences"]}
    click("scenario", "2")
    expect(page.locator("h1")).to_have_text("Công việc hôm nay")
    shot("03-today")
    pair = [
        o
        for o in state()["occurrences"]
        if o["id"] not in before and o["task"].startswith("DEMO-LIVE-")
    ]
    assert len(pair) == 2, pair
    go("timeline")
    for mode, no in [("week", "06"), ("month", "07"), ("quarter", "08")]:
        click("scope", mode)
        shot(no + "-" + mode)
        if mode == "quarter":
            assert page.locator(".matrix thead tr:first-child th[colspan]").count() == 3
            expect(page.locator(".matrix tbody .identity").first).to_be_visible()
            displacement = page.locator(".matrixwrap").evaluate("""
                el => {
                    const cell = el.querySelector("tbody .identity");
                    const before = cell.getBoundingClientRect().left;
                    const scroll = el.scrollLeft;
                    el.scrollLeft = scroll > 0 ? 0 : 600;
                    return [Math.abs(cell.getBoundingClientRect().left - before),
                            Math.abs(el.scrollLeft - scroll)];
                }
            """)
            assert displacement[0] < 1 and displacement[1] > 0, displacement
        cols = page.locator(".matrix thead tr:nth-child(2) th").count()
        assert (
            cols == 7
            if mode == "week"
            else 28 <= cols <= 31
            if mode == "month"
            else 90 <= cols <= 92
        )
    click("scope", "month")
    page.locator("#anchor").fill("2024-02-29")
    expect(page.locator(".matrix thead tr:nth-child(2) th")).to_have_count(29)
    click("scope", "week")
    page.locator("#anchor").fill("2026-12-31")
    expect(page.locator(".subtitle")).to_contain_text("03/01/2027")
    click("current")
    go("tasks")
    shot("09-tasks")
    click("add")
    page.locator("#jobname").fill("QA · direct activation")
    page.select_option("#owner", "DEMO01")
    page.locator("#schedule").fill("10:15:00")
    click("saveJob", "YES")
    expect(page.locator("dialog")).not_to_be_visible()
    assert any(
        j["name"] == "QA · direct activation" and j["active"] == "YES"
        for j in state()["jobs"]
    )
    go("history")
    shot("10-history")
    go("settings")
    for language, title in [("en", "Settings"), ("zh", "设置"), ("vi", "Cài đặt")]:
        page.select_option("#pref-locale", language)
        expect(page.locator("h1")).to_have_text(title)
        for pageName in [
            "overview",
            "today",
            "timeline",
            "tasks",
            "history",
            "settings",
        ]:
            go(pageName)
            expect(page.locator("h1")).to_be_visible()
    go("overview")
    page.set_viewport_size({"width": 1920, "height": 1080})
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    shot("13-overview-1920")
    page.set_viewport_size({"width": 1366, "height": 768})
    click("demo")
    click("pause")
    expect(select("pause")).to_have_text("Tiếp tục ghi Excel")
    click("close")
    page.close()
    while time.time() * 1000 < pair[0]["at"] + 2200:
        time.sleep(0.5)
    request = urllib.request.Request(base + "/api/state", headers={"X-GTM-Session": token})
    with urllib.request.urlopen(request) as r:
        assert r.headers["X-GTM-Lamp"] == "on"
    page = context.new_page()
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.goto(url)
    expect(page.locator("h1")).to_have_text("Công việc hôm nay")
    click("alerts")
    alert_list = page.locator("dialog .alertrows")
    expect(alert_list).to_be_visible()
    assert alert_list.evaluate("el => el.scrollWidth <= el.clientWidth")
    shot("04-active-alert")
    for o in sorted(pair, key=lambda o: o["files"]):
        page.locator(
            'dialog [data-action=detail][data-value="' + o["id"] + '"]'
        ).click()
        if o["files"]:
            assert select("submit").is_disabled()
            page.locator("#upload").set_input_files(
                {
                    "name": "proof.txt",
                    "mimeType": "text/plain",
                    "buffer": b"GTM test evidence",
                }
            )
            expect(select("submit")).to_be_enabled()
            click("remove", "0")
            expect(select("submit")).to_be_disabled()
            page.locator("#upload").set_input_files(
                {
                    "name": "proof.txt",
                    "mimeType": "text/plain",
                    "buffer": b"GTM test evidence",
                }
            )
            shot("05-submission")
        else:
            page.select_option("#performer", "DEMO03")
        assert not next(x for x in state()["occurrences"] if x["id"] == o["id"])[
            "finished"
        ]
        click("submit")
        expect(page.locator("dialog")).not_to_be_visible()
        records = state()["occurrences"]
        updated = next(x for x in records if x["id"] == o["id"])
        assert updated["finished"] and updated["pending"]
        if not o["files"]:
            assert updated["performer"] == "DEMO03" and updated["owner"] == "DEMO01"
            assert any(
                x["id"] == next(x for x in pair if x["files"])["id"]
                and not x["finished"]
                for x in records
            )
            click("alerts")
    click("demo")
    click("pause")
    expect(select("pause")).to_have_text("Tạm dừng ghi Excel")
    click("close")
    records = state()["occurrences"]
    assert all(not x["pending"] for x in records if x["id"] in {o["id"] for o in pair})
    wb = load_workbook(io.BytesIO(req("workbook")), read_only=True)
    for sheet in ["Month", "Quarter"]:
        marked = {r[0] for r in wb[sheet].values if len(r) > 10 and r[10] == "✓"}
        assert {o["id"] for o in pair}.issubset(marked)
    unresolved = {
        o["id"] for o in records if not o["finished"] and o["at"] <= time.time() * 1000
    }
    go("history")
    with page.expect_download() as download:
        click("xlsx")
    exported = load_workbook(download.value.path().open("rb"), read_only=True)
    assert {r[0] for r in exported.active.values}.issuperset(o["id"] for o in pair)
    amended = next(o for o in pair if not o["files"])
    click("detail", amended["id"])
    click("revise")
    page.locator("#authpin").fill("246810")
    page.locator("#authpin").press("Enter")
    page.locator("#reason").fill("Corrected note")
    page.locator("#note").fill("QA revision")
    click("submit")
    expect(page.locator("#dialog")).not_to_be_visible()
    reports = json.loads(req("detail/" + amended["id"]))
    assert len(reports) == 2 and reports[0]["reason"] == "Corrected note"
    # Verify the same history survives relaunch. Reset must archive only the demo.
    req("action", {"kind": "quit"})
    process.wait(timeout=20)
    process, url = launch()
    base, token = url.split("/#")
    restarted = state()["occurrences"]
    assert unresolved.issubset({o["id"] for o in restarted if o["finished"] is None})
    assert all(
        next(x for x in restarted if x["id"] == o["id"])["finished"] for o in pair
    )
    req("action", {"kind": "demo-reset"})
    req("action", {"kind": "quit"})
    process.wait(timeout=20)
    process, url = launch()
    base, token = url.split("/#")
    assert not any(x["id"] in {o["id"] for o in pair} for x in state()["occurrences"])
    assert list(Path(sandbox).glob("DEMO-backup-*"))
    assert not (Path(sandbox) / "Production").exists()
    req("action", {"kind": "quit"})
    process.wait(timeout=20)
    # A new station can configure its first person and shift inside the task editor.
    process, url = launch(False)
    base, token = url.split("/#")
    page.goto(url)
    go("tasks")
    click("add")
    page.locator("#authpin").fill("845913")
    page.locator("#repeatpin").fill("845913")
    page.locator("#repeatpin").press("Enter")
    page.locator("#jobname").fill("First shift check")
    page.locator("#quickcode").fill("LINE01")
    page.locator("#quickname").fill("First operator")
    click("quickEmployee")
    expect(page.locator("#owner")).to_have_value("LINE01")
    click("quickPlan")
    expect(select("quickPlan")).not_to_be_visible()
    page.locator("#schedule").fill("09:15:00")
    click("saveJob", "YES")
    expect(page.locator("#dialog")).not_to_be_visible()
    assert any(
        j["name"] == "First shift check" and j["active"] == "YES"
        for j in state()["jobs"]
    )
    req("action", {"kind": "quit"})
    process.wait(timeout=20)
    assert not external, external
    assert not errors, errors
    print(
        "PASS direct and required-file submission, independent alerts, Excel lock simulation and writeback, locale navigation, three calendar views, task creation and both themes"
    )
