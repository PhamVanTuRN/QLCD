using System.ComponentModel.DataAnnotations;
using System.Globalization;
using QLCD.Application.Features.Activities.Commands;
using QLCD.Application.Features.Finance.Commands;

namespace QLCD.Tests;
public class DecimalValidationCultureTests
{
    [Theory]
    [InlineData("vi-VN")]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void DecimalBoundsValidateAcrossHostCultures(string culture)
    {
        var old=CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);
            AssertValid(new CreateFinanceCommand { LoaiGiaoDich="THU_DOAN_PHI",NguoiGiaoDich="Tổng hợp",SoTien=100000 });
            AssertValid(new CreateActivityCommand { TenHoatDong="Tổng hợp",LoaiHoatDong="PHONG_TRAO",DiaDiem="Tổng hợp",KinhPhi=100000 });
            var amount=typeof(CreateFinanceCommand).GetProperty(nameof(CreateFinanceCommand.SoTien))!.GetCustomAttributes(typeof(RangeAttribute),false).Cast<RangeAttribute>().Single();
            Assert.False(amount.IsValid(0m)); Assert.True(amount.IsValid(0.01m)); Assert.False(amount.IsValid(10000000000000000m));
        } finally { CultureInfo.CurrentCulture=old; }
    }
    private static void AssertValid(object value) { var errors=new List<ValidationResult>(); Assert.True(Validator.TryValidateObject(value,new ValidationContext(value),errors,true),string.Join(";",errors)); }
}
