# 桌面上的改進（Mac 和 Windows 都要做）

2026-12-27 整理。來源是類似專案的使用者回報，使用者看過後決定先做前五項，當天又加了第 6 到 8 項。

- Windows 的部分是在 Mac 上讀程式和文件寫的，**沒有在 Windows 電腦上跑過**。
- 每個判斷都標了根據：**文件**是微軟或原始碼寫的，**推論**是從程式推的，**要實測**是還不知道。
- 第 1、2 項先測，有問題才修。第 3 到 8 項是新功能。
- 12/27 Windows session 在 Windows 11 上確認：`SystemExecutionState` 讀得到別的程式要求「螢幕不要關」（`0x2`）；`FindWindow` 和 `GetGUIThreadInfo` 每次不到 1 微秒。第 3、5 項建議的偵測方式都能用。

| 項目 | Mac | Windows |
|---|---|---|
| 1. 以系統管理員執行的視窗 | 不適用 | 先測 |
| 2. 防毒誤報 | 不適用 | 0.4 版在一台 Windows 11 上測過，沒有被擋。直接在 zip 裡打開、別台電腦還沒試 |
| 3. 全螢幕看影片時收起貓 | 做好了（`DesktopVideo.swift`）。2026-12-27 用 Chrome 全螢幕播影片實際試過，會收起；其他播放器還沒試 | 程式寫好了。2026-12-27 用 Chrome 和 Edge 實際試過，播放時收起、暫停和離開全螢幕會回來；其他播放器還沒試 |
| 4. 截圖不拍到貓 | 做好了（`Desktop.share`），還沒有人實際試過 | 程式寫好了，使用者試過，沒問題 |
| 5. 拖檔案時不顯示毛線球 | 做好了（`Desktop.gather`、`Brain`），還沒有人實際試過 | 程式寫好了，使用者試過，沒問題 |
| 6. 點擊記號選「箭頭」 | 做好了（`Desktop.showOrHideCursor`），還沒有人實際試過 | 做好了，在真的程式裡切換過，使用者還沒試 |
| 7. 簡體中文 | 做好了（`locales/zh-Hans.lproj`），沒有請當地的人看過 | 做好了，只有 Windows 才有的 14 句也沒有請當地的人看過 |
| 8. 面板的大貓可以放大 | 做好了（`PanelZoom.swift`），使用者試過，沒問題 | 做好了，使用者還沒試。右鍵拖和觸控板兩指張開也還沒有人試 |
| 貓被蓋住時換回系統指標 | 做好了（`DesktopCover.swift`），真的系統畫面還沒試 | 本來就有（`SystemProbe.IsCovered`） |
| 遠端桌面控制這台電腦 | 做好了（`DesktopRemote.swift`），還沒有用真的遠端軟體試過 | 沒有查 |

Mac 的做法和限制寫在 `08_desktop.md` 的「看影片、遠端控制、截圖、拖檔案」。

## 兩邊共用的約定

| 名稱 | 意思 | 預設 |
|---|---|---|
| 設定 `capture` | 截圖和錄影不拍到貓 | 關 |
| `InputFrame.carrying`（C# 是 `Carrying`） | 正在拖著東西，例如檔案、圖片、文字 | `false` |

- `CatFrame.yarn` 改成「正在拖，而且沒有帶東西」。`windows/golden/` 不變，因為裡面的輸入都沒有帶東西。
- 開關的文字由 Mac 這邊寫進 `locales/`：`capture`、`capture.note`，Windows 版編譯時會自己帶進去。
- 全螢幕看影片時收起貓固定會做，不做開關（使用者 12/27 決定）。

Windows 加「截圖不拍到貓」開關要改的地方：

- `windows/MeowCursor.Core/Settings/UserSettings.cs:22`、`SettingsFile.cs:17`（寫）和 `:49`（讀）
- `windows/MeowCursor/Desktop/CatLook.cs:15`、`Tray/TrayApp.cs:94`：把選擇交給桌面執行緒
- `windows/MeowCursor/Panel/Pages/ActionsPage.cs:63`：開關本身。多一個，要看放不放得下

## 1. 以系統管理員執行的視窗

**回報**：brocketdesign #7，點了以系統管理員執行的程式，指標就不見。

**他們的原因我們沒有。** 他們有「打字時讓開」的功能，收不到點擊時誤以為使用者在打字，就把指標藏起來。1.3.1 的修法是問「最前面的程式是不是系統管理員」，是的話就不猜。作者自己也寫還沒在真的電腦上試過。

**我們會怎樣**

| 部分 | 在這種視窗上 | 根據 |
|---|---|---|
| 位置：`GetCursorPos`（`DesktopLoop.cs:282`） | 讀得到，貓會跟著走 | 推論。[文件](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getcursorpos)只要求桌面是目前的桌面，沒提到權限 |
| 按鍵：`GetAsyncKeyState`（`MouseInput.cs:75`） | **永遠回報沒按** | [文件](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getasynckeystate)：權限隔離（UIPI）擋住時回傳 0，看的是最前面的視窗 |
| 點擊和滾輪：Raw Input（`MouseInput.cs:37`） | 應該也收不到 | 推論。文件沒寫，brocketdesign 的作者說收不到 |
| 藏指標：`MagShowSystemCursor`（`SystemCursor.cs:36`） | 照樣藏著 | 推論。[文件](https://learn.microsoft.com/windows/win32/api/magnification/nf-magnification-magshowsystemcursor)沒提到權限 |
| 貓的視窗在最上層（`OverlayWindow.cs:51`） | 應該蓋得住，每 0.05 秒檢查一次 | **要實測**。這是唯一會讓指標真的不見的地方 |

所以預期是：貓還在、會跟著走，但點擊和滾動沒有反應。

**怎麼測**（用系統管理員開「記事本」和「終端機」，再測工作管理員）

1. 滑鼠移上去、點進去、打字、捲動、拖視窗。**任何時候都要看得到貓或系統指標。**
2. 把那個視窗設成永遠在最上層（工作管理員有這個選項），再做一次。
3. 停著不動到貓坐下，再移動滑鼠，看會不會馬上跟上。閒置時靠滑鼠事件叫醒，收不到的話最多慢約 1/30 秒。
4. 在這種視窗最前面時按 Ctrl+Alt+Shift+M，確認還救得回指標。

**結果和做法**

- 只有點擊沒反應：不用改，寫成已知限制。
- 貓被蓋住：把這種情況也算進 `DesktopState.Covered`（`CursorGate.cs`），改顯示系統指標。判斷方式是用 `PROCESS_QUERY_LIMITED_INFORMATION` 開那個程式，再讀 `TokenElevation`；**被拒絕也當作是**。結果照程序編號記住，不要每次都問。
- 不要用 `uiAccess`：[文件](https://learn.microsoft.com/windows/win32/winauto/uiauto-securityoverview)說那是給輔助工具用的，而且要簽章。

以後如果做「打字時變淡」，最前面是這種視窗時不要猜，否則會遇到跟他們一樣的問題。

## 2. 防毒誤報

**別人的情況**

| 回報 | 被擋的檔案 | Defender 給的名稱 | 作者的處理 |
|---|---|---|---|
| brocketdesign #42 | 截圖看不到 | `Trojan:Script/Sabsik.FL.A!ml` | 還沒回覆 |
| brocketdesign #47 | `Cat Cursor.exe`，直接在 zip 裡打開 | `Trojan:Script/Wacatac.B!ml` | 還沒回覆 |
| brocketdesign #56 | 下載時就被擋 | 沒寫 | 還沒回覆 |
| SpaceX #6 | 解壓縮後的 `CatCursor.exe`（1.2.0） | 截圖只寫「特洛伊木馬」 | 還沒回覆 |

名稱結尾的 `!ml` 是機器學習猜的，不是比對到已知病毒。兩個專案一個用 C#、一個用 C++，所以跟語言沒有明顯關係。共同點是沒有簽章、剛發佈、很少人下載過，我們也一樣，**不能排除會遇到**。

**VirusTotal（只查雜湊，沒有上傳）**

- 我們的三個檔都查不到，代表還沒有人送去掃過。
- brocketdesign 1.4 的 zip 是 0/67，Microsoft 也沒有報，但還是有使用者被擋。**所以 VirusTotal 乾淨不代表 Defender 不會擋，一定要真的下載一次。**

| v0.3 的檔案 | SHA-256 |
|---|---|
| `Meow-Cursor-0.3-Windows-x64.zip` | `d20cad68fb49a7742d9a4d464d66f9aa3bdadb83c28cdafbf7a1ef00169f2003` |
| `MeowCursor.exe` | `b6e15780f36a4e9967db8c12d20daed3154e158e22a93e203362ca4ae55f895a` |
| `MeowCursor.Guard.exe` | `851707f8c83cbf4c991881c3fd8725236030630be2b40eef4551d5cd32d5caa1` |

**怎麼測**

1. 確認 Defender 的「即時保護」和「雲端提供的保護」都開著，定義檔是最新的。專案資料夾如果設過排除，換一個沒有排除的地方。
2. 用 Edge 從 GitHub Releases 下載，**不要用命令列**，才會跟使用者一樣帶著「來自網路」的標記。
3. 三種都試：直接在 zip 裡打開、解壓縮後打開、對資料夾按右鍵用 Defender 掃描。
4. 看「Windows 安全性 → 保護歷程記錄」。有的話記下名稱和是哪個檔。藍色的 SmartScreen 警告不算，那是沒簽章的正常情況。

**0.4 版的結果**（2026-12-27，一台 Windows 11，定義檔是當天的）

下載頁的 Windows 檔案當天晚上換過一次，版本號不變，改成從 `0fa0c80` 打包（多了背對轉向和呼嚕踏步）。檔案變了，所以重測，下面是新檔案的結果，跟舊檔案一樣。

- 用 Edge 從下載頁下載：下載列沒有警告，Defender 沒有紀錄。
- Defender 掃 zip 和解壓縮後的檔案：沒有發現問題。
- 解壓縮後從檔案總管打開：只有藍色的 SmartScreen 警告，跟 README 寫的一樣。看到後就關掉，沒有按「仍要執行」。
- 同一個 zip 沒有「來自網路」的標記時，能正常啟動，貓會跟著滑鼠走，正常結束後系統指標會回來。
- 還沒試：直接在 zip 裡打開、Chrome 和 Firefox、別台電腦、Windows 10。

| v0.4 的檔案（換過後） | SHA-256 |
|---|---|
| `Meow-Cursor-0.4-Windows-x64.zip` | `983332ffc81a2463beb8912450dec27c5e73275289459c864915f04b5b0d1bd7` |
| `MeowCursor.exe` | `271bbd3e6f2d34d93ec77561fe8c88c113245734b6da9ff9c2d4ab33a7783f30` |
| `MeowCursor.Guard.exe` | `55c36967712e8a12cd2b0ef1ea7de9aa29aad0a29514a169711236bf565f2479` |

**被擋的話**：由使用者把檔案送到 [Microsoft 的誤報頁面](https://www.microsoft.com/wdsi/filesubmission)，要登入，不要代送。長期的做法是簽章。每次發新版檔案都會變，要重測。

## 3. 全螢幕看影片時收起貓

**要的行為**

- 滑鼠所在的螢幕有視窗蓋滿，**而且**正在播影片，才收起貓、換回系統指標。播放器會照平常的方式自己藏指標。
- 影片暫停、離開全螢幕、滑鼠移到別的螢幕，貓就回來。
- 只是全螢幕工作（編輯器、瀏覽器按 F11）不收。使用者 2026-12-27 再確認過：全螢幕而且有播放才收，沒有播放時貓要出現。

**怎麼知道正在播影片**

| 做法 | 優點 | 缺點 |
|---|---|---|
| **A. `CallNtPowerInformation(SystemExecutionState)`，看 `ES_DISPLAY_REQUIRED`**（推薦） | 不用管理員權限、不用加套件。跟 Mac 看的是同一種東西：有沒有人要求螢幕不要關 | 只知道「有人要求」，不知道是誰 |
| B. `GlobalSystemMediaTransportControlsSessionManager` | 知道是哪個程式、播放還是暫停 | 專案要改成指定 Windows 10 版本，會多帶一份系統元件，下載檔變大；文件寫要 `globalMediaControl` 權限，沒有安裝程式的 app 能不能用還沒查證；要播放器自己有登記；聽音樂也算 |
| C. `SHQueryUserNotificationState` 的 `QUNS_BUSY` | 已經在用這個函式 | 只知道有全螢幕程式，分不出影片和工作 |
| D. `powercfg /requests` | 知道是誰 | 要管理員權限 |

A 的根據：

- [文件](https://learn.microsoft.com/windows/win32/api/powerbase/nf-powerbase-callntpowerinformation)：編號 16，輸入要給 `NULL`，回傳 `ES_SYSTEM_REQUIRED`（1）、`ES_DISPLAY_REQUIRED`（2）、`ES_USER_PRESENT`（4）的組合。
- [Chromium 的原始碼](https://github.com/chromium/chromium/blob/main/services/device/wake_lock/power_save_blocker/power_save_blocker_win.cc)：不讓螢幕關掉時，會用 `PowerRequestDisplayRequired`。
- [別的專案的實測](https://github.com/expo/exact/pull/4531)：Windows 11、一般權限，從另一個程式讀，要求期間從 `0x1` 變成 `0x3`，結束後變回來。

會誤判的情況，兩邊都先接受，因為一般指標會出現，照樣能用：

| 情況 | Mac | Windows |
|---|---|---|
| 放映簡報、全螢幕視訊會議 | 會收起來 | 會收起來 |
| 旁邊的螢幕在播影片，這個螢幕全螢幕工作 | 不會，知道是哪個程式要求的 | 會收起來 |
| 開了讓螢幕常亮的工具（PowerToys Awake 之類），又全螢幕工作 | 不會，同上 | 會收起來 |

Windows 真的有人反映再加 B。2026-12-27 在 Windows 11 上量過，Chrome 和 Edge 暫停後都會馬上放掉 `ES_DISPLAY_REQUIRED`，約 0.3 秒貓就回來，所以現在不用加。

Windows 要另外排除 Alt+Tab 選視窗的畫面：它也蓋滿螢幕，影片還在播的話會被當成全螢幕影片。

**怎麼判斷蓋滿**

- 用滑鼠底下的視窗，`IsCovered`（`SystemProbe.cs:71`）已經有 `WindowFromPoint` 加 `GetAncestor`。
- `GetWindowRect` 蓋滿 `MONITORINFO.rcMonitor`，不是 `rcWork`。
- **要排除桌面**：`Progman`、`WorkerW` 本來就蓋滿螢幕。沒排除的話，小視窗播影片、滑鼠移到桌面，貓就會不見。
- 工作列設成自動隱藏時，最大化的視窗也會蓋滿。**最大化而且有標題列**的才不算，因為有些播放器全螢幕時標題列的樣式還在。
- 滑鼠在播放器的右鍵選單或控制列上時，改看它的擁有者視窗，不然貓會跑回來一下。

**改哪裡**

1. `SystemProbe.cs`：新增判斷的函式。
2. `DesktopLoop.cs:199`：放在每 0.5 秒的那一段。
3. `CursorGate.cs:31`：`DesktopState` 加 `Video`，讓 `showCat` 變成 `false`。後面收起貓、還原指標都是現成的。
4. `CursorGateTests.cs:25`：`Blockers` 加一項。

**注意**：貓收起來之後不會跑 `Step`，所以 `space.Pointer` 停在舊的位置（`DesktopLoop.cs:183`）。這裡要自己呼叫 `GetCursorPos`，否則滑鼠移到別的螢幕，貓不會回來。

**怎麼測**

- Edge 和 Chrome 的 YouTube、Netflix 或其他串流、「電影與電視」或「媒體播放器」、VLC，各播一次全螢幕：約 0.5 秒內收起，暫停後回來。靜音的影片也試一次。
- 全螢幕但沒有影片：Edge 按 F11、VS Code 按 F11，貓要在。
- 小視窗播影片，滑鼠移到桌面和其他視窗，貓要在。
- 工作列自動隱藏、視窗最大化、背景在播影片，貓要在。
- 兩個螢幕：一邊全螢幕影片，滑鼠移到另一邊，貓要回來。

不確定播放器有沒有要求螢幕不要關，可以在 PowerShell 用 `CallNtPowerInformation` 讀，或用管理員權限跑 `powercfg /requests` 對照。

## 4. 截圖不拍到貓

**要的行為**：`capture` 打開時，截圖和錄影裡沒有貓，也沒有標記；自己的螢幕上照樣看得到。

**做法**：對兩個視窗（`CatView.cs:99`）呼叫 `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`，關掉時用 `WDA_NONE`。設完用 `GetWindowDisplayAffinity` 讀回來確認，失敗就寫進紀錄；兩個視窗只要有一個失敗，就兩個都改回來。

**能不能用在我們的視窗上**：應該可以。

- 有些 layered 視窗會失敗，錯誤碼是 8（`ERROR_NOT_ENOUGH_MEMORY`）。[別的專案的實測](https://github.com/AFK-surf/invar/pull/2034)發現，原因是從來沒呼叫過 `SetLayeredWindowAttributes`。
- 我們在 `OverlayWindow.cs:37` 有呼叫。他們測過跟我們一樣的視窗樣式，加上這個呼叫後就成功（Windows Server 2022）。
- Windows 10 22H2 有人回報失敗，但那個視窗的做法不同。**Windows 10 要實測。**
- 還是失敗的話，改成先設好這個，再加上 `WS_EX_LAYERED` 和 `WS_EX_TRANSPARENT`。

**版本**：Windows 10 2004（組建 19041）以上。[文件](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity)說更舊的版本會變成 `WDA_MONITOR`，也就是截圖裡出現一塊沒有內容的視窗，所以舊版不要呼叫，開關也不要顯示。

**副作用**：分享螢幕、錄影時，對方看不到貓，系統指標又是藏著的，所以**對方看不到滑鼠在哪裡**（推論）。這是預設關的原因，開關的說明要寫出來。

**怎麼測**：打開後用這些各拍一次，都不能有貓、毛線球，也不能有黑塊：Win+Shift+S、PrtSc、Xbox Game Bar 錄影、OBS（顯示器擷取的兩種方式）、Teams 或 Meet 分享畫面。另外看遠端桌面連進來和「放大鏡」裡還看不看得到貓，以及開著時順不順、CPU 有沒有變高。關掉後要恢復拍得到。

## 5. 拖檔案時不顯示毛線球

**要的行為**：拖著檔案、圖片、文字時，不畫毛線球，貓的動作不變，看起來像推著檔案走。毛線球的位置照平常畫標記或系統的游標形狀。移動視窗、拉捲軸時照舊有毛線球。

**下面兩種也不畫**（使用者 12/27 試用後要求，會擋住），都看按下那一刻，維持到放開為止：

- 在我們自己的控制面板裡拖：滑桿、轉貓、拖標題列都算。
- 游標不是一般箭頭：手指（YouTube 的進度條）、文字（選取文字）、十字、縮放。

**改哪裡**

1. `Contracts.cs:13` 加 `Carrying`。
2. `Brain.cs:105`：`Yarn = mode == Mode.Drag && !f.Carrying`。
3. `DesktopLoop.cs:255` 填入。只在左鍵按著時才問。

**怎麼知道有沒有帶東西**：兩個條件，符合一個就算。

1. `FindWindow("SysDragImage")` 找得到，而且看得見。這是系統拖曳時跟著滑鼠的那張半透明圖。
2. `GetGUIThreadInfo(0)` 的 `hwndCapture` 類別是 `CLIPBRDWNDCLASS`。這是拖曳時抓住滑鼠的隱藏視窗，沒有半透明圖的程式應該也抓得到（推論，來自 Nemo-TuTu 的程式）。

**可靠程度**

- 兩個都**沒有寫在微軟的文件裡**，以後可能會變。找不到時就照舊畫毛線球，不會壞掉。
- `SysDragImage` 有[微軟問答的回覆](https://learn.microsoft.com/en-us/answers/a/2020151)提到，Nemo-TuTu 1.0.3 也是這樣做，兩個條件都用。他們發佈了，但我沒有查到有人回報好不好用。
- 系統事件 `EVENT_SYSTEM_DRAGDROPSTART` 不能用：[文件](https://learn.microsoft.com/windows/win32/winauto/event-constants)寫系統不會送，要各個程式自己送。
- Nemo 還會猜滑鼠是不是從檔案總管開始拖。不建議，在空白處拉選取框會猜錯。

**認出是拖檔案後，維持到放開為止**，兩邊都一樣。

**要注意**：開始拖曳後，系統可能慢幾格才建立那個視窗，毛線球會閃一下。測的時候錄影逐格看，有的話再處理。Mac 沒有另外處理：拖曳剪貼簿的次數在下一格就看得到，通常比毛線球（移動 5 pt 才出現）早，但還沒有真人拖過。

**怎麼測**

- 沒有毛線球：檔案總管和桌面拖檔案、瀏覽器拖圖片、拖網址、拖一段選取的文字、Outlook 拖附件、Word 裡拖文字。
- 沒有毛線球：拖 YouTube 進度條、選取文字、拉視窗邊緣（縮放游標）、控制面板的滑桿。
- 有毛線球：移動視窗、拉捲軸、桌面空白處拉選取框。
- 標準答案的測試（`BrainTests`）照樣要全過。

## 6. 點擊記號多一個「箭頭」

**為什麼**：約 10 個類似的專案都能留著原本的箭頭。怕指標不見的人比較敢用；遇到認不出來的遠端軟體，也能靠它解決。

- 順序：雷射點、肉球、箭頭、不顯示。設定 `marker` 存 `arrow`；舊版讀不懂這個值，會用預設的雷射點。
- 系統指標不藏，貓照樣跟在旁邊。不畫紅點，按鈕上的那一圈、文字游標也不用自己畫。點下去的漣漪、推毛線球照舊。
- 選了箭頭，「截圖時不拍到貓」的說明要換成 `capture.note.arrow`，因為這時錄影和分享畫面看得到箭頭（Windows session 發現的）。
- 面板的圖示用系統的箭頭。四個排一列，Mac 每個寬 61 pt，中間不留空。英文的 `marker.paw` 為此縮短成 Paw。

## 7. 簡體中文

- `locales/zh-Hans.lproj`，語言選單排在繁體中文後面。
- 挑語言時，中文要看用哪種字：`zh-TW`、`zh-HK`、`zh-MO`、`zh-Hant-*` 是繁體；`zh-CN`、`zh-SG`、`zh-Hans-*` 是簡體。`Languages.Match` 現在只比第一段，要改。
- Windows 要另外寫 `Text/windows/zh-Hans.strings`，再改 `csproj`、`OwnName`、手寫字型，`package.ps1` 要留著 `zh-Hans` 的資源。
- 用詞見 `10_languages.md`。

## 8. 面板的大貓可以放大

使用者要求：每一頁都能放大，畫花紋時也要；最小就是現在的樣子，最大要看得清楚要畫的細節。操作和規則寫在 [06_control_panel.md](06_control_panel.md) 的「放大看大貓」，兩邊一樣：1 到 8 倍、指著的地方不動、轉動和做動作時跟著同一個部位、不能移到貓的外面。

- 算法在 `PanelZoom.swift` 的 `PanelLens` 和 `PanelStage` 的 `zoom`、`pan`、`see`、`gaze`，可以直接照搬。
- Windows 的操作：滾輪是放大，觸控板兩指張開會送 Ctrl 加滾輪；按住右鍵拖是移動；Ctrl＋、Ctrl－、Ctrl 0。觸控板兩指滑也是滾輪事件，跟滑鼠分不出來的話，就一律當成放大。
- 原本的「看哪裡」留著，按「頭」「身體」就放大到那裡；自己放大或移動過，三顆都不選。
- 翻譯新增 `zoom.in`、`zoom.out`、`stage.zoom`，回到整隻用原本的 `paint.view.whole`。
- 檢查照 `scripts/check/panel/testZoom.swift`。
- 按住左鍵上下拖也要能移動，左右拖是轉動，看一開始的 4 pt 決定（使用者 2026-12-27 反映只能左右轉、不能上下移動）。
- Windows 分不出兩指滑和滑鼠滾輪，所以一律是放大，也沒有「兩指點兩下」；畫花紋時滾輪從轉動改成放大。

**同時修掉的問題，Windows 也要查**：拿貓原本沒有的顏色畫花紋（例如白貓畫橘色），畫布上會變成洋紅色。13 種毛色有 31 種組合會發生。存檔、桌面和匯出都是對的。修法是畫布那隻貓先補上 `CoatPaint.spare` 的顏色（`Coat.forPainting`）。

## 一定要在 Windows 電腦上由人測的

- 第 1 項全部，尤其是貓會不會被系統管理員的視窗蓋住。
- 第 2 項全部，要用瀏覽器真的下載。
- 第 3 項：各種播放器有沒有要求螢幕不要關。
- 第 4 項：Windows 10，以及 OBS、Teams、遠端桌面、放大鏡。
- 第 5 項：各種程式的拖曳，還有毛線球會不會閃一下。
