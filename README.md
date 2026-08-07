# 淘宝/天猫一次性定时下单助手

这是一个 Windows 本地桌面程序。用户在程序内嵌的淘宝页面中自行登录，配置商品属性、数量、执行时间、最高订单金额和收货地址摘要。程序到点后尝试提交订单，但不会付款。

只有在淘宝“我的订单 → 待付款”中核验到本次新增且唯一匹配的订单，程序才会显示：

> 下单成功，请自行付款。

## 运行要求

- Windows 10/11 x64。
- Microsoft Edge WebView2 Runtime。Windows 通常已经包含；缺失时程序会显示微软官方下载地址。
- 程序必须保持运行，或隐藏到系统托盘。彻底退出后不会执行任务。
- 程序采用单实例运行；重复启动会提示打开已有窗口，避免同一任务被两个进程执行。
- 不需要安装 Chrome 或 Edge 扩展。

## 使用流程

1. 启动 `ScheduledOrderHelper.exe`。
2. 在右侧内嵌淘宝页面中自行登录。
3. 粘贴淘宝或天猫商品链接，点击“读取商品”。
4. 程序从商品主详情购买区生成独立属性选择器；逐组确认颜色、套餐、尺寸等页面实际存在的选项，再确认数量、执行时间、最高订单金额和收货地址摘要。
5. 点击“保存一次性任务”。
6. 保持程序运行；关闭窗口时选择“隐藏到系统托盘”。
7. 核验下单成功后，程序只弹出静音提示。用户自行前往淘宝付款，或在订单页取消。

执行时间格式为 `yyyy-MM-dd HH:mm`，按程序显示的 Windows 当前时区解释。页面读取的预约时间只是预填值，保存前仍需用户确认。

当前显示为“敬请期待”、未开售或不可购买的属性选项仍可作为预约目标，界面会标注“当前不可购买”。程序只保存用户选择的完整属性组合，不会替换为同组其他可用选项；到点后持续等待该组合开放，最长十分钟。组合开放后会重新核验实际价格，超过最高金额时停止下单。

## 关闭与恢复

- 点击窗口关闭按钮会显示“彻底退出”和“隐藏到系统托盘”。
- 存在活动任务时，彻底退出需要二次确认。
- 程序不设置 Windows 登录后自动启动。
- 重启程序后，未来任务恢复计时；错过计划时间的任务会询问是否立即执行，不会擅自补单。
- 如果上次中断在提交或核验阶段，恢复后只检查待付款订单，不会直接再次提交。

## 安全边界

- 不自动付款，不保存淘宝密码、支付密码或支付信息。
- 不绕过验证码、登录校验、限购或平台风控。
- 商品属性只从唯一的主详情购买区读取，排除右下角悬浮、固定、弹窗和重复规格面板。
- 提交前核验商品 ID、完整有序属性组合、数量、金额上限和地址摘要。
- 目标属性不可用时只等待原组合，不自动选择或替换成其他规格。
- 每次提交后先核验订单；结果不确定时禁止再次提交。
- 最长尝试窗口为计划时间起十分钟。
- 所有提醒静音，不播放声音，也不闪烁任务栏。
- 登录会话、任务和日志只保存在当前用户的 `%LOCALAPPDATA%\ScheduledOrderHelper`。

## 构建与测试

需要 .NET 10 SDK 和 Node.js。Node.js 只用于运行本地页面脚本契约测试，不是最终 EXE 的运行依赖。

```powershell
npm install
dotnet restore ScheduledOrderHelper.sln
dotnet build ScheduledOrderHelper.sln -c Release --no-restore
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-build
dotnet publish src\ScheduledOrderHelper.App\ScheduledOrderHelper.App.csproj -c Release -r win-x64 --self-contained true -o artifacts\win-x64
```

发布产物位于 `artifacts\win-x64\ScheduledOrderHelper.exe`。

本地商品页夹具可通过以下命令启动：

```powershell
powershell -ExecutionPolicy Bypass -File tools\fixture-host\fixture-host.ps1
```

## 已知限制

- 淘宝和天猫页面结构会变化。页面适配失效时程序会停止并提示，不会使用屏幕坐标盲点。
- 库存、网络、账号状态和平台限制都可能导致下单失败，程序不保证抢购成功。
- 发布配置支持单文件，但 WebView2 Runtime 仍是独立的 Windows 组件。
- 当前仓库未配置代码签名证书，未签名 EXE 可能触发 Windows 安全提示。
- 自动化测试使用本地夹具和模拟浏览器，不会创建真实订单；每次页面适配更新后仍需用低风险商品做人工验收。

使用者应自行确认自动化操作符合淘宝/天猫账号规则及适用条款。
