namespace Gtm;

internal sealed partial class Main
{
    async Task DemoMenu()
    {
        if (!station.IsDemo) return;
        var f = new Form(this, "DEMO · Thử nghiệm|DEMO · Scenarios|DEMO · 演示场景");
        f.Label(station.Root); f.Label("PIN thử nghiệm · 246810|Demo PIN · 246810|演示 PIN · 246810");
        f.Fields.Children.Add(Btn("Báo sau 1 phút|Alert in 1 minute|1 分钟后提醒", async () => { await Run(() => station.CreateDemoAlerts(1)); await Poll(true); }));
        f.Fields.Children.Add(Btn("Hai báo động đồng thời|Two concurrent alerts|两个同时提醒", async () => { await Run(() => station.CreateDemoAlerts(1, 2)); await Poll(true); }));
        f.Fields.Children.Add(Btn("Tạm dừng ghi Excel|Pause Excel writer|暂停写入 Excel", () => Run(() => station.PauseDemoWriter(true))));
        f.Fields.Children.Add(Btn("Tiếp tục ghi Excel|Resume Excel writer|继续写入 Excel", async () => { await Run(() => station.PauseDemoWriter(false)); await Poll(true); }));
        f.Fields.Children.Add(Text("Ca đêm dùng workspace riêng qua Start Night Demo.cmd. Thoát và mở Start Demo.cmd để trở lại giờ thật.|Night simulation uses a separate workspace via Start Night Demo.cmd. Exit and open Start Demo.cmd to return to real time.|夜班模拟使用独立工作区。运行 Start Night Demo.cmd，退出后运行 Start Demo.cmd 返回真实时间。"));
        f.Fields.Children.Add(Btn("Mở tệp mẫu|Open sample files|打开示例文件", () => Open(Path.Combine(station.Root, "samples"))));
        f.Fields.Children.Add(Btn("Mở workbook demo|Open demo workbook|打开演示工作簿", () => Open(state!.Workbook)));
        f.Fields.Children.Add(Btn("Mở tệp đã nộp|Open submitted files|打开已提交文件", () => Open(Path.Combine(station.Root, "attachments"))));
        f.Fields.Children.Add(Btn("Đặt lại demo và thoát|Reset demo and exit|重置演示并退出", async () =>
        {
            if (MessageBox.Show(f.Window, L("Lưu bản demo hiện tại rồi tạo mới ở lần mở tiếp theo?|Archive this demo and initialize a new one on next launch?|归档当前演示并在下次启动时创建新演示？"), "GTM", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await Run(() => File.WriteAllText(Path.Combine(station.Root, "reset.request"), "reset")); f.Window.Close(); await Exit();
        }));
        await f.ShowSave(() => Task.CompletedTask, "Đóng|Close|关闭");
    }
}
