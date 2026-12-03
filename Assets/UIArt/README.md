# UIArt —— 按 `ui.docx` 还原的主界面皮肤

本目录是主界面（`Assets/Scenes/CardTest_Stage2Integration.unity`）的一套「换皮」资源，
美术方向完全取自 `UI.docx` 里的 25 张参考图（暗红丝绒桌布 + 深绿皮革面板 + 金色浮雕描边）。

> 只换皮、不改布局：所有 RectTransform 的位置与尺寸保持原样，仅替换 `Image.sprite / type / color`
> 与 `TMP_Text.color`。

## 目录

```
Assets/UIArt/Sprites/   皮肤贴图（Sprite，已配好 9-slice 边框）
```

## 贴图与文档页的对应关系

| 贴图 | 来源（UI.docx 页） | 用途 | 9-slice 边框 (l,b,r,t) |
| --- | --- | --- | --- |
| `ui_desktop_bg` | 桌面背景 | `DesktopRoot` 全屏底图 | Simple |
| `ui_panel_window` | 通用窗口 | 商店 / 打工 / 背包 / 论坛 / 邮件 / 新闻 / 私聊 大窗口 | 68,65,68,53 |
| `ui_panel_popup` | 提示弹窗 | 弹窗类面板 | 52,66,52,78 |
| `ui_panel_plate` | 角色展示框 | 主界面中所有小面板、分组底板 | 40,24,40,24 |
| `ui_portrait` | 角色展示框 | `LivePlaceholder`（小久的立绘面板） | 69,61,69,49 |
| `ui_button` | UI通用按钮 | 所有文字按钮（买入 / 卖出 / 关闭 / 退出 / 购买 / 使用…） | 130,70,130,70 |
| `ui_input` | 输入框 | `InputField (TMP)` 买卖数量输入框 | 184,37,99,37 |
| `ui_timebar` | 时间条 | `TopBar` 当日进度条外框 | 235,53,51,53 |
| `ui_track` | —（按同一配色程序生成） | Slider / Scrollbar 底槽 | 22,22,22,22 |
| `ui_fill` | —（按同一配色程序生成） | Slider / Scrollbar 填充与滑块 | 22,22,22,22 |
| `ui_icon_forum` | 论坛 | `ChatButton(论坛按钮)` | Simple |
| `ui_icon_mail` | 邮件 | `MailButton(邮件按钮)` | Simple |
| `ui_icon_news` | 新闻 | `NewsButton(新闻按钮)` | Simple |
| `ui_icon_dm` | 私聊（信息） | `DMButton(私聊按钮)` | Simple |
| `ui_icon_shop` | 商店（银行） | 备用（当前商店按钮仍为文字按钮） | Simple |
| `ui_icon_work` | 打工 | 备用 | Simple |
| `ui_icon_endday` | 结束当天 | 备用 | Simple |
| `ui_icon_repay` | 还款 | 备用 | Simple |
| `card_back` | 卡牌未翻开 | 卡背 | Simple |
| `card_front` | 卡牌已翻开 | 卡面 | Simple |
| `card_selected` | 选择该卡牌 | 选中态 | Simple |
| `card_up` | 涨卡面 | 上涨标识 | Simple |
| `card_down` | 跌卡面 | 下跌标识 | Simple |

## 配色

| 名称 | 色值 |
| --- | --- |
| 金 `GOLD` | `#E0BE73` |
| 米白 `CREAM` | `#F3E7CC` |
| 弱化 `MUTED` | `#B8A984` @ 70% |
| 遮罩 `DIM` | `#050507` @ 78% |
| 面板微调 `PANEL_TINT` | `#F2F6EF` |

## 重新生成 / 复用

* `card_*` 与 `ui_icon_*` 均是从 `UI.docx` 内嵌图片里把白底扣成透明后裁边得到的。
* `ui_track` / `ui_fill` 是按上表配色用程序绘制的，可与任意面板组合。
* 如果之后还要换皮，只需替换 `Sprites/` 下的同名贴图并保持 9-slice 边框，无需改场景。
