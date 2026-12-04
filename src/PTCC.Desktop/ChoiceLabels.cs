using System.Globalization;
namespace Gtm;

internal sealed partial class Main
{
    sealed class ChoiceLabels(Main host) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string raw = value?.ToString() ?? "";
            var employee = host.state?.People.FirstOrDefault(p => p.Code == raw);
            if (employee != null) return employee.Code + " · " + employee.Name;
            return host.L(raw switch
            {
                "D" => "Hằng ngày|Daily|每天",
                "W" => "Hằng tuần|Weekly|每周",
                "M" => "Hằng tháng|Monthly|每月",
                "Q" => "Hằng quý|Quarterly|每季度",
                "ONCE" => "Một lần|Once|一次",
                "DAY" => "Ca ngày|Day shift|白班",
                "NIGHT" => "Ca đêm|Night shift|夜班",
                "DAY,NIGHT" => "Cả hai ca|Both shifts|两个班次",
                "YES" => "Có|Yes|是",
                "NO" => "Không|No|否",
                "HIGH" => "Cao|High|高",
                "NORMAL" => "Bình thường|Normal|普通",
                "LOW" => "Thấp|Low|低",
                "" => "Chọn…|Select…|请选择",
                _ => raw
            });
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
