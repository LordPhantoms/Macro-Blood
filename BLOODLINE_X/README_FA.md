# ItzCyrus Macro — پروژه دسکتاپ ویندوز

**Developed by ItzCyrus ♥**

ItzCyrus Macro یک برنامه Native ویندوزی با C# و WPF است؛ وب‌سایت یا PWA نیست.

## پیش‌نیاز ساخت

- Windows 10 یا Windows 11 نسخه x64
- .NET 10 SDK
- Visual Studio با پشتیبانی از .NET 10 و Desktop development with .NET، یا PowerShell و .NET CLI

> کاربر نهایی پس از انتشار Self-contained به نصب جداگانه .NET Runtime نیاز ندارد.

## باز کردن و اجرای سورس

1. ZIP را Extract کنید.
2. فایل `BLOODLINE_X.sln` را با نسخه سازگار Visual Studio باز کنید.
3. در صورت درخواست، اجازه دهید NuGet Restore انجام شود.
4. پیکربندی را روی `Release` و پلتفرم را روی `x64` قرار دهید.
5. پروژه `BLOODLINE_X` را اجرا کنید.

## ساخت فایل EXE مستقل با PowerShell

در پوشه اصلی پروژه، PowerShell را باز کنید و اجرا کنید:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\Build-Release.ps1
```

یا فرمان مستقیم:

```powershell
dotnet restore .\BLOODLINE_X.sln
dotnet publish .\BLOODLINE_X\BLOODLINE_X.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\publish
```

فایل خروجی در `publish\ItzCyrus Macro.exe` ساخته می‌شود.

## ساخت EXE با GitHub Actions

فایل Workflow آماده در مسیر زیر قرار دارد:

```text
.github/workflows/build-windows.yml
```

1. پوشه پروژه را در یک Repository گیت‌هاب قرار دهید و Push کنید.
2. در مخزن، بخش **Actions** را باز کنید.
3. گردش‌کار **Build ItzCyrus Macro (Windows x64)** را انتخاب کنید.
4. روی **Run workflow** بزنید (یا با Push به شاخه `main` اجرای خودکار را انجام دهید).
5. پس از پایان موفق، Artifact با نام `ItzCyrus-Macro-Windows-x64` را از اجرای Workflow دریافت کنید.

## قابلیت‌های پیاده‌سازی‌شده

### Macro Studio

- تشخیص رها شدن کلیک راست با `GetAsyncKeyState`
- توالی اصلی `Q → E → Q → =`
- زمان نگه‌داشتن پیش‌فرض ۳۰ میلی‌ثانیه برای هر کلید، مطابق رفتار واقعی فایل اصلی
- کلید تغییر وضعیت سراسری پیش‌فرض Delete؛ گزینه‌های Home، F8 و F9 نیز موجودند
- شمارنده اجراهای این جلسه و شمارنده کل ذخیره‌شده
- توقف اضطراری و آزادسازی کلید در صورت لغو توالی
- استفاده از `SendInput` استاندارد ویندوز؛ بدون دستکاری حافظه بازی یا دور زدن Anti-Cheat

### Crosshair Studio

- پنجره Overlay شفاف، Topmost و Click-through
- اشکال Cross، Cross + Dot، Dot و Circle
- رنگ، طول افقی و عمودی، فاصله مرکز، ضخامت، شفافیت و حاشیه
- جابه‌جایی X/Y، مرکزدهی و پروفایل‌های قابل ذخیره/به‌روزرسانی/تغییرنام/حذف
- تنظیم مجدد محدوده Overlay هنگام تغییر نمایشگرها

> برخی بازی‌ها در حالت Exclusive Fullscreen ممکن است Overlay دسکتاپ را نمایش ندهند. حالت Borderless یا Windowed معمولاً سازگارتر است. مرکز Overlay بر اساس نمایشگر اصلی است و محدوده پنجره، نمایشگرهای مجازی متصل را پوشش می‌دهد.

### FPS Boost Center

- خواندن درصد CPU با `GetSystemTimes`
- خواندن RAM و حافظه آزاد با `GlobalMemoryStatusEx`
- شناسایی CPU و GPU از اطلاعات در دسترس ویندوز
- نمایش مصرف حافظه پردازش‌ها و ورودی‌های استاندارد Startup (فقط خواندنی)
- میانبرهای Windows Game Mode، Graphics، Power و Startup Settings
- نمایش پیشنهادهای امن بر اساس پردازش‌های پرمصرف؛ هیچ برنامه‌ای خودکار بسته نمی‌شود
- پاک‌سازی فایل‌های قدیمی‌تر از ۲۴ ساعت در پوشه Temp کاربر، فقط پس از تأیید؛ فایل‌های جدید، قفل‌شده و مسیرهای Reparse/Junction نادیده گرفته می‌شوند
- هیچ سرویس حیاتی، Defender یا Windows Update غیرفعال نمی‌شود
- هیچ افزایش FPS مشخصی تضمین نمی‌شود

### Settings و ذخیره‌سازی

تنظیمات در مسیر زیر ذخیره می‌شوند:

```text
%LOCALAPPDATA%\ItzCyrus Macro\settings.json
```

امکانات شامل اجرای ویندوزی، شروع Minimized، Minimize to Tray، کنترل انیمیشن و اعلان‌ها است. ورودی‌های Startup در بخش FPS خواندنی هستند؛ مدیریت تغییرات Startup از صفحه تنظیمات خود ویندوز انجام می‌شود.

## تحلیل سورس اصلی

تحلیل بخش‌به‌بخش و توضیح دقیق زمان‌بندی فایل `BloodLine.py` در `SOURCE_ANALYSIS_FA.md` قرار دارد. نکته مهم: در کد واقعی پایتون، ۳۰ میلی‌ثانیه مدت نگه‌داشتن هر کلید است و مکث اضافه‌ای بین کلیدها تعریف نشده است.

## نکات تست و محدودیت‌ها

- بسته ZIP شامل سورس و تنظیمات ساخت است؛ در محیط تولید این بسته Windows و .NET SDK در دسترس نبود، بنابراین کامپایل WPF یا اجرای EXE در این محیط انجام نشده است.
- برای کامپایل نهایی از GitHub Actions با Windows Runner یا یک سیستم Windows x64 دارای .NET 10 SDK استفاده کنید.
- خروجی تعریف‌شده `Release / win-x64 / Self-contained / Single-file` است.
- ورودی سراسری ممکن است در برخی بازی‌ها، پنجره‌های Elevated یا محیط‌های دارای محدودیت ورودی متفاوت عمل کند.
- Overlay در حالت Exclusive Fullscreen همه بازی‌ها تضمین‌شده نیست.

## Credits

- Original macro creators: **AmirAlone** و **KasraKhaeN**
- Desktop implementation and UI: **ItzCyrus**
- Made with ♥ by ItzCyrus
- روبیکا: https://rubika.ir/joinc/EDCABAIB0WFVWZAIBSKTIGWNOQHUMUOG
