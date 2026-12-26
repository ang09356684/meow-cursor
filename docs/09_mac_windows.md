# Mac 和 Windows 的系統差異

**目前只有 Mac 版。Windows 版還沒動工，這份是動工前的對照。** Windows 欄依微軟官方文件整理，都還沒有實測；標「待測」的要先做原型才能確定。

現在的程式用的是 Mac 專用技術，不能直接在 Windows 執行。

## 哪些可以沿用

| 內容 | Windows 能不能用 |
|---|---|
| 黑糖、粉圓、13 種基本毛色的花紋資料 | 直接沿用 |
| 動作、行為、骨架、體型的邏輯（`Animations`、`Brain`、`Pose`、`Rig`、`Physique` 等，約 1,300 行） | 算法沿用。用到的 `simd` 是 Apple 的函式庫，要換掉 |
| 貓的畫法（`Shader.swift`） | 算法沿用，從 Metal 改寫成 HLSL |
| 花紋貼圖、點擊標記、特效 | 資料和算法沿用，用 Direct2D 重寫 |
| 透明視窗、藏游標、讀滑鼠 | 重做，見下表 |
| 控制面板 | 重做。Mac 用的 SwiftUI 在 Windows 沒有 |
| 照片做新貓 | 沒有對應功能。工具靠 Apple 的影像辨識去背和找關節，先在 Mac 做好貓，再把 `.json` 拿到 Windows |

## 系統功能對照

| 項目 | Mac（現在的做法） | Windows（預計做法） | 差在哪裡 |
|---|---|---|---|
| 透明視窗 | 無邊框 `NSPanel` ＋ Metal 圖層 | Win32 視窗 ＋ DirectComposition，畫布用 `CreateSwapChainForComposition` | 兩邊都能做半透明邊緣 |
| 點擊穿過貓 | `ignoresMouseEvents` | `WS_EX_LAYERED` ＋ `WS_EX_TRANSPARENT` | 效果相同 |
| 永遠在最上層 | 視窗層級設在系統游標旁，高於選單、Dock 和全螢幕 app | `WS_EX_TOPMOST` | Windows 沒有「游標層」，別的最上層視窗可能蓋住貓。待測 |
| 藏系統游標 | 私有功能 `SetsCursorInBackground` ＋ `CGDisplayHideCursor` | `MagShowSystemCursor(FALSE)`，Windows 8 以上 | Windows 是公開功能，比較穩。備案是 `SetSystemCursor` 換成空白游標 |
| 程式異常結束後還原游標 | 系統自動還原，已實測強制結束也會 | 待測。用備案時要自己呼叫 `SPI_SETCURSORS` 還原 | **風險最高**：沒還原的話，使用者會看不到游標 |
| 程式卡死時還原游標 | 背景計時器發現沒回應就結束自己（`DesktopGuard.swift`） | 同樣的做法，但結束前要先確認游標會還原 | Windows 若不會自動還原，要另外開一支小程式負責 |
| 判斷游標形狀 | 讀出圖片，跟已知的圖比對 | `GetCursorInfo` 取得代號，跟系統游標比對 | Windows 較簡單。藏起來之後還讀不讀得到，待測 |
| 判斷系統忙碌 | 彩色轉圈沒有代號，靠顏色特徵判斷 | 忙碌 `IDC_WAIT`、背景執行 `IDC_APPSTARTING` | Windows 較準 |
| 滑鼠位置 | `NSEvent.mouseLocation`，原點在左下、y 往上 | `GetCursorPos`，原點在左上、y 往下 | y 要反過來，否則上下顛倒 |
| 滑鼠按鍵 | 輪詢，加上系統的按鍵計數補漏 | Raw Input（`RIDEV_INPUTSINK`，在背景也收得到） | 不用 `WH_MOUSE_LL`：處理太慢會被系統悄悄移除，程式不會知道 |
| 滾輪 | 全域監聽；觸控板有精細數值 | Raw Input 的滾輪事件 | 數值單位不同，捲動速度要重調 |
| 音量鍵 | CoreAudio 屬性監聽 | `IAudioEndpointVolumeCallback` | 效果相同。兩邊換輸出裝置都要重新掛上 |
| 更新節奏 | `CADisplayLink`，跟著滑鼠所在的螢幕 | 跟著 DXGI 或 DWM 的畫面更新 | 待測：會不會比游標慢一格 |
| 螢幕縮放 | 倍率通常是 1 或 2 | 125%、150% 等，每個螢幕可以不同；用 Per-Monitor V2 與 `WM_DPICHANGED` | 描邊粗細和視窗大小要跟著倍率重算 |
| 鎖定、切換使用者 | 系統通知，加上每 0.5 秒查一次 | `WTSRegisterSessionNotification` | 效果相同 |
| 常駐圖示 | 選單列 | 右下角系統匣 | 位置不同，功能相同 |
| 設定存在哪裡 | `UserDefaults`（`local.catcursor`） | `%APPDATA%\CatCursor` 裡的設定檔 | 兩邊不會自動同步 |
| 自己新增的貓 | `~/Library/Application Support/CatCursor/cats` | `%APPDATA%\CatCursor\cats` | 檔案格式相同，可以直接複製；`.meowcat` 也是同一種格式，兩邊可以互傳 |
| 安裝檔 | `.app`，本機簽章，macOS 14 以上 | `.exe` 或安裝程式 | 給別人用時，兩邊沒有正式簽章都會跳出安全警告 |

## Windows 上做不到或受限的情況

- **系統管理員權限的確認畫面**：Windows 會切到獨立的安全桌面，別的程式畫不上去。這時要讓系統自己的游標正常出現。
- **以系統管理員身分執行的視窗**：一般權限的程式會受限，貓可能被蓋住，或收不到滑鼠動作。待測。
- **獨佔全螢幕的遊戲**：貓可能畫不上去。待測；偵測到時應該自動暫停並還原游標。
- **觸控或手寫筆**：系統會自己把游標收起來（`CURSOR_SUPPRESSED`），貓也要跟著收起來。

## 動工時的順序

1. **先做小原型**，只驗證風險最高的四件事：藏得住游標、異常結束會還原、貓跟得上滑鼠、點擊穿得過去。不行就換做法，不先做完整版。
2. 選程式語言。兩個方向：
   - Swift for Windows：動作和行為的程式可以大量沿用，但 `simd` 要找替代，控制面板的選擇也少。
   - C# 或 C++：Windows 的資源多，但動作和行為要整份改寫。
3. 移植動作與行為。用同一組滑鼠輸入分別跑兩邊，比對每一格的動作和位置，確保貓的反應一樣。
4. 移植畫法，同一個姿勢的圖兩邊並排對照毛色。
5. 桌面整合、控制面板、安裝檔。
6. 在真的 Windows 電腦上驗收。手感、藏游標和多螢幕，用虛擬機測不準。

## 動工前要先決定

- 有沒有 Windows 電腦可以測試、是 10 還是 11。這台 Mac 沒有 Windows 環境。
- 要不要給別人用。要的話得處理簽章，否則 SmartScreen 會跳警告。

## 參考資料

- 視窗：[Window Features](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)、[Windows Composition Engine 的透明視窗](https://learn.microsoft.com/en-us/archive/msdn-magazine/2014/june/windows-with-c-high-performance-window-layering-using-the-windows-composition-engine)
- 游標：[MagShowSystemCursor](https://learn.microsoft.com/en-us/windows/win32/api/magnification/nf-magnification-magshowsystemcursor)、[SetSystemCursor](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setsystemcursor)、[SystemParametersInfo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfoa)、[CURSORINFO](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-cursorinfo)
- 滑鼠：[RAWINPUTDEVICE](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawinputdevice)、[LowLevelMouseProc](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc)
- 音量：[Endpoint Volume Controls](https://learn.microsoft.com/en-us/windows/win32/coreaudio/endpoint-volume-controls)
- 鎖定：[WM_WTSSESSION_CHANGE](https://learn.microsoft.com/en-us/windows/win32/termserv/wm-wtssession-change)
- 螢幕縮放：[High DPI Desktop Application Development](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows)
- 權限：[Security Considerations for Assistive Technologies](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview)、[UAC 設定](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/settings-and-configuration)
- 安全警告：[SmartScreen reputation](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)
- Swift 在 Windows 沒有 `simd`：[SR-9563](https://bugs.swift.org/browse/SR-9563)（動工時要再確認現況）
