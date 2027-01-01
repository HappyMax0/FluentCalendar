# FluentCalendar（WinUI3）-万年历、黄历、节假日调休

## 简介
此应用可查看中国大陆、香港特别行政区、澳门特别行政区、台湾、澎湖、金门、马祖的节假日放假调休日期与倒计时，公历对应农历天干地支纪年、生肖、宜忌、神煞、五行纳音、日九星、十二建星、二十八宿，日期间隔计算与推算，支持闰月的公历农历双向转换，并支持同步 Microsoft / Google 账户日历及外部 ICS 日历订阅。

## 节假日数据来源
在 设置 > 日历 > 节假日地区（或“节假日”页面）切换地区，数据会缓存到本地，当年及以后年份每 7 天自动刷新一次；中国大陆内置 2025–2027 年离线兜底数据，首次启动或离线时也可正常显示休/班标记。选定台湾、澎湖、金门、马祖地区时，应用内所有公元年份自动附带民国纪年。

| 地区 | 数据源 |
| --- | --- |
| 中国大陆 | [NateScarlet/holiday-cn](https://github.com/NateScarlet/holiday-cn)（国务院放假通知，含调休；通过 jsDelivr 多个镜像并行下载，GitHub 原始地址作为备用，内置 2025–2027 离线兜底） |
| 香港特别行政区 | [香港政府 1823 公众假期 iCal](https://www.1823.gov.hk/common/ical/tc.ics) |
| 澳门特别行政区 | [澳门特区政府入口网站公众假期 iCal](https://www.gov.mo/zh-hant/public-holidays/ical/) |
| 台湾、澎湖、金门、马祖 | [ruyut/TaiwanCalendar](https://github.com/ruyut/TaiwanCalendar)（行政院人事行政总处办公日历表，含补行上班日） |

## 同步 Microsoft / Google 日历与 ICS 订阅
在 设置 > 账户与同步 中连接账户或添加外部 `.ics`（RFC 5545）日历订阅后，应用会只读同步日程（去年 1 月至明年 12 月，每 30 分钟自动刷新，也可手动“立即同步”），并在月视图中以圆点标记，在右侧黄历详情中列出。

登录使用系统浏览器 + OAuth 2.0 授权码(PKCE)，应用不接触密码；刷新令牌使用 Windows DPAPI 加密保存在本机。本应用是开源的桌面客户端，不内置密钥，使用前需要自行注册 OAuth 客户端，并把客户端 ID 填入设置页（或 `Models/Accounts/AccountManager.cs` 中的 `Default*` 常量）：

* **Microsoft**：在 [Microsoft Entra 应用注册](https://entra.microsoft.com/) 创建应用，账户类型选“任何组织目录中的账户和个人 Microsoft 账户”，平台选“移动和桌面应用程序”并添加重定向 URI `http://localhost`，API 权限添加 `Calendars.Read`、`User.Read`。
* **Google**：在 [Google Cloud Console](https://console.cloud.google.com/) 启用 Google Calendar API，创建“桌面应用”类型的 OAuth 客户端（需同时填写客户端密钥，桌面应用的密钥不具备保密性）。

## 下载地址
[Microsoft Store](https://apps.microsoft.com/detail/9NBDV523LTZN)

## 致谢
感谢[Shomnipotence](https://github.com/Shomnipotence)贡献的图标和设计