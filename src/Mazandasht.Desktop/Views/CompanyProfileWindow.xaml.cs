using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class CompanyProfileWindow : Window
    {
        private byte[] _logoBytes;
        public CompanyProfileWindow() { InitializeComponent(); LoadProfile(); }
        private void LoadProfile()
        {
            var p=CompanyProfileService.Load();
            DisplayNameBox.Text=p.DisplayName; LegalNameBox.Text=p.LegalName; ActivityBox.Text=p.Activity;
            NationalIdBox.Text=p.NationalId; RegistrationNumberBox.Text=p.RegistrationNumber;
            EconomicCodeBox.Text=p.EconomicCode; PhoneBox.Text=p.Phone; MobileBox.Text=p.Mobile;
            EmailBox.Text=p.Email; WebsiteBox.Text=p.Website; ManagerNameBox.Text=p.ManagerName;
            AddressBox.Text=p.Address; _logoBytes=p.LogoBytes; ShowLogo();
        }
        private void SelectLogo_Click(object sender,RoutedEventArgs e)
        {
            var dialog=new OpenFileDialog { Title="انتخاب لوگوی شرکت",Filter="تصاویر (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",CheckFileExists=true,Multiselect=false };
            if(dialog.ShowDialog(this)!=true)return;
            var info=new FileInfo(dialog.FileName);
            if(info.Length<=0||info.Length>2*1024*1024){MessageBox.Show("حجم لوگو باید بیشتر از صفر و حداکثر ۲ مگابایت باشد.","MindMazand",MessageBoxButton.OK,MessageBoxImage.Warning);return;}
            try {
                var bytes=File.ReadAllBytes(dialog.FileName); BitmapImage image;
                using(var stream=new MemoryStream(bytes)){image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();if(image.PixelWidth>4096||image.PixelHeight>4096)throw new InvalidOperationException("ابعاد لوگو نباید از ۴۰۹۶ پیکسل بیشتر باشد.");image.Freeze();}
                _logoBytes=bytes;LogoPreview.Source=image;LogoStatusText.Text=Path.GetFileName(dialog.FileName)+" · "+info.Length.ToString("N0")+" bytes";
            } catch(Exception ex){MessageBox.Show("فایل تصویر قابل خواندن نیست: "+ex.Message,"MindMazand",MessageBoxButton.OK,MessageBoxImage.Error);}
        }
        private void RemoveLogo_Click(object sender,RoutedEventArgs e){_logoBytes=null;LogoPreview.Source=null;LogoStatusText.Text="لوگوی اختصاصی ثبت نشده است.";}
        private void ShowLogo()
        {
            if(_logoBytes==null||_logoBytes.Length==0){LogoPreview.Source=null;LogoStatusText.Text="لوگوی اختصاصی ثبت نشده است.";return;}
            try{using(var stream=new MemoryStream(_logoBytes)){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();image.Freeze();LogoPreview.Source=image;}LogoStatusText.Text="لوگوی ذخیره‌شده در پروفایل شرکت";}
            catch{_logoBytes=null;LogoPreview.Source=null;LogoStatusText.Text="لوگوی قبلی قابل نمایش نیست؛ لطفاً تصویر معتبر انتخاب کنید.";}
        }
        private void Save_Click(object sender,RoutedEventArgs e)
        {
            try {
                CompanyProfileService.Save(new CompanyProfile { DisplayName=DisplayNameBox.Text,LegalName=LegalNameBox.Text,Activity=ActivityBox.Text,
                    NationalId=NationalIdBox.Text,RegistrationNumber=RegistrationNumberBox.Text,EconomicCode=EconomicCodeBox.Text,
                    Phone=PhoneBox.Text,Mobile=MobileBox.Text,Email=EmailBox.Text,Website=WebsiteBox.Text,
                    ManagerName=ManagerNameBox.Text,Address=AddressBox.Text,LogoBytes=_logoBytes });
                DialogResult=true;
            } catch(Exception ex){MessageBox.Show("ذخیره پروفایل شرکت انجام نشد: "+ex.Message,"MindMazand",MessageBoxButton.OK,MessageBoxImage.Error);}
        }
        private void Cancel_Click(object sender,RoutedEventArgs e){DialogResult=false;}
    }
}
