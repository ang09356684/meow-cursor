# 桌面整合（macOS）

把系統游標藏起來，用透明視窗畫一隻貓代替它。這份寫做法、原因、流程和怎麼檢查。
**全部功能都不需要使用者授權**（不用輔助使用、輸入監控、螢幕錄製）。

主體是 `Desktop.swift`；`DesktopCursor.swift` 管游標、`DesktopWindow.swift` 管視窗、`DesktopVolume.swift` 管音量、`DesktopGuard.swift` 管卡死保護、`DesktopNap.swift` 管睡熟後的循環播放、`DesktopVideo.swift` 和 `DesktopRemote.swift` 管看影片和遠端控制的判斷。
資料流：桌面層填 `InputFrame` → `Brain.update` → 得到 `CatFrame` → 桌面層照著畫。兩個型別都在 `Contracts.swift`。`Brain` 不碰系統，桌面層不決定動作。

## 1. 問題與做法對照表

每一項都不需要授權，表裡不另列。標 ⚠ 的有風險，見第 3 節。

### 視窗

| 要達到的行為 | 用什麼 | 為什麼這樣選 |
|---|---|---|
| 背景透明 | `NSPanel`，樣式 `.borderless`；`isOpaque = false`、`backgroundColor = .clear`、`hasShadow = false`。貓畫在 `CAMetalLayer`（`isOpaque = false`） | 系統直接合成，邊緣可以半透明 |
| 點擊穿透 | `ignoresMouseEvents = true` | 點擊由系統直接送給下面的 app，我們不用轉送 |
| 不搶焦點，也不會跟著被隱藏 | 樣式 `.nonactivatingPanel`，`canBecomeKey`、`canBecomeMain` 回傳 `false`；`hidesOnDeactivate`、`canHide` 都是 `false` | 打字的視窗不會失去焦點。`NSPanel` 預設在 app 失去焦點時會隱藏 |
| 永遠在最上層 | `level` 用 `.cursorWindow` 層：標記 2147483630，貓低一層 | 高於選單列、Dock、彈出選單 |
| 可以走到螢幕外 | 覆寫 `constrainFrameRect`，原樣回傳 | 系統預設會把視窗推回螢幕內 |
| 貓和點擊點各自移動 | 兩個視窗：標記 65×65 pt 貼著指標；貓的視窗跟著 `CatFrame.root` | 標記要最準，每格都動；貓每秒約動 60 次就夠 |
| 移動視窗省 CPU ⚠ | 在同一個螢幕裡用 `CGSMoveWindow`，其他情況用 `setFrameOrigin` | `setFrameOrigin` 每次都通知「幕前調度」，移動時 CPU 多一倍。跨螢幕、跨在兩個螢幕上時要讓 AppKit 移，倍率和更新率才會跟著換 |
| 螢幕交界不亂跳 | `sendEvent` 攔下「視窗移動了」的通知（`.windowMoved`），不給 AppKit 處理 | 跨在兩個螢幕上時，AppKit 收到通知會把視窗拉回上一個螢幕的舊位置，下一幀又被移回來，看起來就是亂跳。0.2 以前都會，**0.3 修好**。攔下後改成自己問系統視窗在哪（`CGSGetWindowBounds`），不對就移回來 |
| 特效不被切掉 | 貓的畫布每邊多留 `Effects.margin`（0.42 單位）。大小 58 時視窗是 196×196 pt | 對話框、愛心會超出貓的畫布 |

### 游標

| 要達到的行為 | 用什麼 | 為什麼這樣選 |
|---|---|---|
| 藏住系統游標 ⚠ | `CGDisplayHideCursor`／`CGDisplayShowCursor`，前後把 `SetsCursorInBackground` 打開再關掉。用 `hidden` 旗標保證成對 | 我們一直在背景，要靠這個屬性才能在背景控制游標。**做完要馬上關**：一直開著，我們會把別的程式的游標改成箭頭，VS Code 編輯區的「I」就不見了，選字時也會出現毛線球（2026-12-27 實測）。實測藏兩次就要還原兩次 |
| 系統又把游標叫出來 ⚠ | `enforce()`：用 `CGCursorIsVisible` 檢查，看得到就先還原再藏。每 0.1 秒一次 | 真人操作時確實發生過。先還原再藏，計數才不會累加 |
| 讀目前的形狀 ⚠ | `NSCursor.currentSystem`（圖和熱點）。先看 `CGSCurrentCursorSeed`，號碼變了才讀 | 讀一次約 0.3 ms；看號碼幾乎不花時間 |
| 判斷是哪一種 ⚠ | 跟箭頭、手指、箭頭轉圈三張圖逐點比對。彩色轉圈看特徵：熱點外一圈都不透明、很鮮豔、至少 4 種色相 | 系統只給圖，不給名稱；彩色轉圈沒有公開的圖可以比對 |

判斷結果怎麼用：

- **箭頭**：只畫標記。**手指**：標記外加一圈，雷射點放大 1.35 倍；推滑桿、進度條時不加（`Desktop.ringed`），才不會擋住拉鈕。
- **箭頭轉圈、彩色轉圈**：`InputFrame.busy = true`，貓做「載入中」。
- **其他**（文字、縮放、十字、app 自訂）：在熱點位置直接畫原本的游標圖，使用者才知道現在能做什麼。
- **控制面板正在畫花紋**：滑鼠在畫布上時 `Desktop.aside` 回傳 true，貓的視窗收起來，按鍵和滾輪也不傳給貓，只留游標；離開畫布就回來。見 [12_paint_coat.md](12_paint_coat.md) 第 6 節。

### 滑鼠與音量

| 要達到的行為 | 用什麼 | 為什麼這樣選 |
|---|---|---|
| 指標位置 | 每次更新讀 `NSEvent.mouseLocation` | 一次約 0.1 µs，而且一定是最新的位置 |
| 左、右、中鍵 | `NSEvent.pressedMouseButtons`，再加 `CGEventSource.counterForEventType` 的按下次數。次數增加但現在沒按著，就補一幀 | 閒置時 1/30 秒才讀一次，輕點可能已經放開 |
| 滾輪 | `NSEvent.addGlobalMonitorForEvents(.scrollWheel)`。自己的面板上另用 `addLocalMonitorForEvents`。從沒收到過時才看滾輪計數，給正值 | 只有事件裡有方向和距離，計數只知道有在滾。全域監聽收不到自己 app 的事件 |
| 音量鍵 | `AudioObjectAddPropertyListenerBlock` 監聽 `kAudioHardwareServiceDeviceProperty_VirtualMainVolume` 與 `kAudioDevicePropertyMute`，值真的變了才算 | 不攔鍵盤就不用授權；從選單調音量也有反應。輸出裝置沒有這兩個屬性時不會喵 |
| 換耳機、喇叭 | 監聽 `kAudioHardwarePropertyDefaultOutputDevice`，換了就改掛新裝置 | 換裝置本身不算調音量 |

### 更新節奏與省電

| 狀態 | 時鐘 | 讀滑鼠、移動標記 | 重畫貓 |
|---|---|---|---|
| 有動靜 | `NSWindow.displayLink`（掛在標記視窗） | 跟螢幕更新率（120Hz 就是 120 次） | 最多約 60 次（120Hz 每兩格一次） |
| 閒置 | `Timer`，每秒 30 次 | 30 次 | 最多 15 次 |
| 睡熟 | 同上 | 30 次 | 不畫，系統重複播放先畫好的一輪（`DesktopNap`） |
| 收起（鎖定、睡眠）、暫停 | 收起時只剩每 0.5 秒檢查一次；暫停時沒有任何計時器 | 不動 | 不畫 |

- **進入閒置**：沒有輸入，而且 `CatFrame.active` 是 false，持續 0.25 秒。離開：下一次輪詢發現有動靜就恢復，最多等約 1/30 秒。
- **停下滑鼠約 15 秒後才會省電。** 貓坐著、理毛都算有動靜，要到趴下才算閒置。關掉「休息」時是停下 4 秒後。
- 跟畫面上那張差不到四分之一像素就不重畫（`Rig.shift`）。省了多少、怎麼量見 `13_performance.md`。
- 標記的圖只在樣子變了才重畫（`MarkerKey`）。貓整個在螢幕外時不畫。
- `dt` 限制在 0.001–0.1 秒，睡眠喚醒或卡頓後貓不會暴衝。

### 螢幕、Space、睡眠、結束

| 要達到的行為 | 用什麼 | 為什麼這樣選 |
|---|---|---|
| Retina 清晰、顏色正確 | 依 `backingScaleFactor` 決定畫布像素，座標對齊到實際像素；圖層標成 sRGB | 倍率變了，`layoutChanged()` 會重排。廣色域螢幕上毛色才不會過飽和 |
| 位置準到半個 pt | 視窗放在整數 pt，剩下的小數用 `sublayerTransform` 位移，所以視窗大 1 pt | 實測系統會把視窗位置捨去到整數，差到 1 pt。改完誤差在 0.25 pt 內 |
| 多螢幕 | 全程用全域座標；`displayLink` 會跟著視窗所在的螢幕走 | 不用自己管每個螢幕的更新率 |
| 接拔螢幕、改解析度 | 收到 `didChangeScreenParameters` 就收起再重來 | 倍率和更新率都可能變，重來最簡單 |
| 全螢幕 app、每個桌面空間 | `collectionBehavior`：`.canJoinAllSpaces`、`.fullScreenAuxiliary`、`.stationary`、`.ignoresCycle`；切換空間時重新排到最前 | 也不會出現在視窗切換裡 |
| 沒有 Dock 圖示 | `.accessory` 模式，打包版另設 `LSUIElement` | 常駐工具；入口是選單列的貓臉 |
| 睡眠、鎖定、切換使用者 | 收起貓並還原游標。通知只用來觸發檢查，真正的狀態每 0.5 秒直接問系統（`CGDisplayIsAsleep`、`CGSessionCopyCurrentDictionary`）⚠ | 漏收通知也會自己恢復 |
| 螢幕保護 ⚠ | 只能靠開始、結束的通知。漏收結束時，滑鼠一動就當作結束 | 系統沒有狀態可以查 |
| 異常結束時還原游標 | 不用寫程式：程序一消失，系統就還原 | 實測 SIGTERM 與 `kill -9` 後 0.1 秒內回來 |

### 看影片、遠端控制、被蓋住、截圖、拖檔案

都不需要權限。為什麼要做、別人怎麼做，見 `14_desktop_requests.md`。

| 情況 | 要達到的行為 | 怎麼判斷 |
|---|---|---|
| 全螢幕看影片（`DesktopVideo.swift`，固定會做，沒有開關） | 跟鎖定時一樣收起，換回系統游標，讓播放器自己藏。影片暫停或離開全螢幕，最多 0.5 秒回來 | 兩件事都成立：滑鼠所在的螢幕現在是某個程式的全螢幕（`CGSCopyManagedDisplaySpaces`，`type` 是 4，附程式編號）⚠，而且同一個程式正要求不要關螢幕（`IOPMCopyAssertionsByProcess`） |
| 遠端桌面控制這台 Mac（`DesktopRemote.swift`） | 系統游標出現，貓照樣跟著。回到自己的滑鼠 0.5 秒後再藏 | 每 5 秒看有沒有遠端軟體在執行，有才監聽滑鼠，看移動滑鼠的是哪個程式 |
| 貓被系統的畫面藏起來或蓋住，例如編輯控制中心、鑰匙圈的密碼視窗（`DesktopCover.swift`） | 系統游標出現，貓照樣跟著。看得到貓了就再藏，都在 0.5 秒內 | 問系統標記的視窗還在不在畫面上，以及有沒有別的視窗疊在它上面、又蓋到滑鼠那一點。幾乎透明的不算 |
| 點擊記號選「箭頭」（`marker` = `arrow`） | 系統游標一直看得到，貓跟在旁邊。不畫標記，只留漣漪和毛線球 | 設定 |
| 截圖、錄影、分享畫面（設定 `capture`，預設關） | 打開後拍不到貓。**分享畫面時對方也看不到指標**，所以預設關 | 兩個視窗的 `sharingType` 設成 `.none` |
| 拖檔案、網頁的進度條、選取文字、控制面板裡的滑桿 | 不畫毛線球，免得蓋住；動作不變，像是推著檔案走。按下時是一般箭頭，又不是在拖東西，才有毛線球，例如移動視窗 | 三個條件符合一個就不畫，維持到放開：按下時游標不是一般箭頭（`Desktop.delicate`）；按下的位置在自己的視窗上（`Desktop.ownWindow`）；按下後「拖曳」剪貼簿的次數變了（只看次數，不讀內容） |

- 游標是一般箭頭的滑桿（例如系統的音量滑桿、有些播放器的進度條）分不出來，還是會有毛線球。要分得出來得有輔助使用權限。
- 不能只看視窗大小：有瀏海的 Mac 上，最大化和全螢幕的視窗一樣大。單純全螢幕工作不收。
- Chrome 在暫停、拉進度條時會短暫取消「不要關螢幕」的要求，實測約 0.5 秒，這時貓會跑回來一下。
- 系統的播放元件不會要求不要關螢幕，只查得到它在出聲音，所以 QuickTime 和 TV 另外認（全螢幕又有聲音就收）。沒有聲音的影片收不到。
- 全螢幕的視訊會議也會收起來。這時一般指標會出現，照樣能用，所以不另外做開關。
- 有沒有被蓋住，用假的視窗清單和自己的視窗測過；真的系統畫面（編輯控制中心、密碼視窗）還沒試。別的程式也把整片視窗放在最上面時，箭頭和貓會同時出現，照樣能用。
- 剛放上去的視窗，系統要過一下才查得到，所以貓剛出現的那一次不檢查。
- 遠端軟體認的是程式名稱（`DesktopRemote.hosts`）。macOS 自己有一個 Siri 服務也叫 `parsecd`，要排除。

### 卡死保護（`DesktopGuard.swift`）

程式卡死但沒結束時，游標會一直藏著，使用者什麼都點不了。所以游標藏著的時候，背景每秒問主執行緒一次，連續 5 次沒回應就用 `SIGKILL` 結束自己，系統隨即還原游標。實測約 6 秒。

- 數「幾次沒回應」，不是量時間。睡眠或程序被暫停時計時器也會停，醒來不會誤判。
- 不走正常的結束流程，因為那要靠已經卡住的主執行緒。
- 暫停、鎖定時游標已經還原，就不監看。
- 發生過沒有，可以查：`log show --last 1d --predicate 'subsystem == "local.catcursor"'`。
- 結束後要自己重新打開 app。還沒在正式 app 上真的卡死過，測的是同一段程式。

## 2. 從啟動到結束

1. `main.swift`：讀貓的設定檔、建立 Metal，設成 `.accessory`，交給 `AppController`。
2. `AppController.apply()`：把設定交給桌面層和 `Brain`。沒有暫停就呼叫 `desktop.start()`。之後設定一變就再跑一次。第一次啟動或還沒有貓時會打開面板。
3. `start()`：建兩個視窗、掛音量與滾輪監聽、訂閱系統通知、開每 0.5 秒的檢查。
4. `resume()`：**先把貓畫到定位，再藏游標**，中間不會兩個都看不到。
5. `step()`，每次更新：讀游標形狀 → 讀輸入 → `brain.update` → 移動並重畫貓 → 移動標記 → 決定要不要換節奏。
6. 鎖定或睡眠：`suspend()` 還原游標、收起視窗。解除後 `resume()`。
7. 暫停或結束（選單「結束」）：`stop()` 還原游標、拆掉所有監聽。

## 3. 私有或不穩定的 API

函式在執行時用 `dlsym` 找，找不到就略過，程式還是打得開。下表的「沒有它會怎樣」是照程式推的，除了另外註明的，沒有實際拿掉試過。

| 名稱 | 性質 | 沒有它會怎樣 |
|---|---|---|
| `CGSMainConnectionID`、`CGSSetConnectionProperty`（`SetsCursorInBackground`） | 私有 | 在背景藏不住游標，會同時看到兩個。**最關鍵** |
| `CGSCopyManagedDisplaySpaces` | 私有 | 全螢幕看影片時貓不會收起，其他一樣 |
| `CGSMoveWindow` | 私有 | 改用 `setFrameOrigin`，移動時 CPU 約多一倍，其他一樣（這項有實際拿掉量過） |
| `CGSGetWindowBounds` | 私有 | 通知照舊交給 AppKit，貓在兩個螢幕的交界會亂跳 |
| `NSCursor.currentSystem` | 公開，但 SDK 標頭寫明**未來版本一律回傳 nil** | 只剩標記：看不出文字、手指游標，也偵測不到忙碌 |
| `CGCursorIsVisible` | 公開，10.9 起棄用 | 系統把游標叫出來後不會再藏 |
| `CGSCurrentCursorSeed` | 私有 | 改成每 0.1 秒讀一次形狀，較耗電 |
| `NSCursor` 的 `busyButClickableCursor` | 私有 | 箭頭轉圈會照原圖畫，貓不做「載入中」 |
| `com.apple.screenIsLocked`／`screenIsUnlocked`、`CGSSessionScreenIsLocked` | 沒有文件的名稱 | 鎖定畫面上可能看不到游標 |
| `com.apple.screensaver.didstart`／`didstop` | 沒有文件的名稱 | 貓會留在螢幕保護上 |

- 只在 macOS 26.6 實測。每次系統大更新後，先照第 5 節檢查游標。
- 用了私有 API，不能上 App Store。

## 4. 設定與打包

設定存在 `UserDefaults`，打包版的檔案是 `~/Library/Preferences/local.catcursor.plist`。讀到壞值就用預設。

- `catID` 哪隻貓（空的就是第一隻）、`language` 介面語言（沒有就是跟系統）、`scale` 大小（87，面板上寫 100%；範圍 43.5–174，也就是 50–200%，1 單位幾 pt）、`panelSize` 控制面板的寬高（沒拉過就沒有）、`marker` 標記（`laser`；另有 `paw`、`arrow`、`none`）。
- `effects` 特效（開）、`rest` 休息動作（開）、`capture` 截圖時不拍到貓（關）、`paused` 暫停（關）、`launchedOnce` 是否啟動過（寫在 `App.swift`）、`startupAsked` 是否自動登記過開機自動啟動（寫在 `Startup.swift`）。
- `physiques`、`coatEdits`：每隻貓調過的體型、毛色，存成 JSON。
- 使用者的貓都存在 `~/Library/Application Support/CatCursor/cats/`。

**開機自動啟動**（`Startup.swift`，用系統的 `SMAppService.mainApp`，會出現在「系統設定 → 一般 → 登入項目」）：

- 規則跟 Windows 版一樣：放在「應用程式」裡的，第一次打開就自動登記，**只做這一次**。之後不管在 app 裡或系統設定關掉，都不會自己加回去。
- 自己編譯的 `dist/` 那份不會主動登記，要的話自己打開開關。
- 開關顯示的是系統的狀態，不是自己記的，所以在系統設定改了也會跟著變。打開選單、面板變成使用中的視窗時各問一次。
- 問系統要跨程序，平常約 2 ms，在背景問，才不會卡住游標。
- 沒登記過時系統回報 `notFound`，不是錯誤。本來就關著的再關一次會丟錯誤，所以成不成功只看最後的狀態。
- 還在下載資料夾就打開時，macOS 會從唯讀的暫存位置執行（路徑有 `/AppTranslocation/`），登記了下次找不到，所以請使用者先移到「應用程式」。
- 登入時由系統打開的那次不會跳出面板（`Startup.openedAtLogin`）。
- 12/27 用另一個識別碼的小程式實測過：ad-hoc 簽章可以登記；同一個位置換成新版，登記還在。**沒有真的登出再登入試過。**

`scripts/build.sh` 產生 `dist/Meow Cursor.app`：編譯 → 組裝（執行檔、`locales/*.lproj`、Info.plist）→ 複製圖示 → 簽章 → 離開專案資料夾跑一次，確認畫得出引導頁。`cats/` 的範例貓不會放進去。全部成功才換掉舊的，並做出 `dist/Meow-Cursor-<版本>.zip`。

- Info.plist 登記了 `.meowcat` 檔，在 Finder 連按兩下會用這個 app 打開。
- 識別碼 `local.catcursor`，最低 macOS 14.0，只有這台電腦的架構（arm64）。
- 編譯器會把原始碼路徑（含電腦帳號名稱）寫進執行檔，打包時用 `strip` 拿掉；bundle 裡還找得到家目錄路徑就會失敗。
- 簽章是 ad-hoc，沒有公證。別人下載後第一次打開預期會被擋，README 寫了怎麼放行，還沒在別台 Mac 試過。要省掉這一步，得加入 Apple Developer Program 做簽章和公證。
- **發佈新版本**：改 `scripts/build.sh` 的 `VERSION` → 跑檢查和打包 → commit、push → `gh release create v<版本> dist/Meow-Cursor-<版本>.zip` → 改每一份 README 最上面的下載連結（網址有版本號，直接下載檔案），再 push。Mac 和 Windows 的連結分開，只發一邊就只改那一邊。zip 只放在 GitHub Releases，不進版控。
- **重新打包不會更新正在跑的那一份**，要從選單列結束再打開。

## 5. 怎麼檢查

`scripts/check.sh` 測桌面層的卡死保護（9 項，含睡眠、選單、對話框不誤判），以及看影片和遠端控制的判斷（18 項，不開視窗）。`scripts/check/perf.sh same state` 測該收起、該還原游標時有沒有做到（22 項，貓在螢幕外，看不到）。`scripts/check/perf.sh same desk` 測視窗位置、停下對準、睡熟與醒來（9 項）；`same border` 測兩個螢幕的交界（10 項，要接兩個螢幕）。`desk` 和 `border` 會在桌面上多跑一隻貓。**游標、滾輪、音量、鎖定沒有自動測試**。要寫的話有現成的入口：`readPointer`（換成模擬路徑，不用動真滑鼠）、`pointerOnly`（不理真的點擊和滾輪）、`isBlocked`（模擬鎖定），以及 `steps`、`draws`、`idle`、`suspended`、`cursor.rehides`。測試程式要自己限時結束。先請使用者暫停貓，否則會有兩隻。

查游標現在看不看得到（另一個程序也查得到）。存成 `vis.swift`，用 `swift vis.swift` 執行，0 是藏住、1 是看得到：

```swift
import CoreGraphics
import Foundation
let f = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CGCursorIsVisible")!
print(unsafeBitCast(f, to: (@convention(c) () -> Int32).self)())
```

**已實測**（2026-12-26，macOS 26.6、M4、單螢幕 120Hz）：

| 項目 | 結果 |
|---|---|
| 藏與還原 | 正常結束、SIGTERM、`kill -9` 都正確還原。被系統叫出來後約 90 ms 再藏住 |
| 游標形狀 | 箭頭、文字、手指、縮放、十字、兩種忙碌都認得。忙碌是測試時自己設的，不是真的有 app 當掉 |
| 收起與恢復、滾輪 | 收起只用模擬的鎖定、螢幕變更測過。滾輪監聽收得到，數值有正有負 |
| 本程式 CPU（單核） | 測試版、大小 58：移動 5–15%、閒置約 1%、睡覺冒 Zzz 約 2%。打包版、大小 91（2026-12-26，使用者實際使用中）：停著約 6%、一直移動 15–40%、連續 13 分鐘平均 10%，記憶體約 185 MB |
| 系統的 WindowServer | 移動時約 40%，平常 10–20% |
| 睡覺時的耗用（2026-12-27，v0.2 優化前、大小 110、用電池，連續 55 秒） | CPU 13–17%（單核）、GPU 約 9%、CPU 耗電約 0.02 W、記憶體 167 MB（最高 285 MB）、沒有網路連線。螢幕鎖定時 CPU、GPU 都是 0%，記憶體 89 MB |

上面是優化前的數字。優化後的數字和做法見 `13_performance.md`。

**只能真人試**（截至 2026-12-26 都沒有結果紀錄）：

| 項目 | 怎麼試 | 要看到什麼 |
|---|---|---|
| 點擊、拖曳 | 左右中鍵、快速輕點、拖檔案、選文字 | 下面的 app 正常反應；貓有對應動作 |
| 滾輪 | 觸控板與一般滑鼠 | 縮成球滾，方向正確 |
| 音量鍵 | 按一次；接上耳機再按一次 | 喵一次；接耳機當下不喵 |
| 鎖定、睡眠、螢幕保護、切換使用者 | 各做一次再回來 | 鎖定畫面有正常游標；回來後貓恢復 |
| 全螢幕 app、切換桌面空間 | 全螢幕的編輯器與瀏覽器 | 貓還在最上層 |
| 全螢幕看影片 | YouTube 按全螢幕、QuickTime、TV；播放中、暫停、離開全螢幕 | 播放時貓收起，暫停或離開就回來 |
| 拖檔案 | 從 Finder 拖檔案、從網頁拖圖片、拖 YouTube 進度條、選文字，再試移動視窗 | 只有移動視窗時有毛線球；拖檔案也不會閃一下 |
| 被蓋住 | 控制中心按「編輯控制」；打開會問密碼的視窗 | 看得到箭頭，關掉後 0.5 秒內換回貓 |
| 截圖 | 打開「截圖時不拍到貓」後按 ⌘⇧3、⌘⇧4、錄影 | 圖裡沒有貓和標記 |
| 遠端控制 | 用另一台電腦連進來（Parsec、AnyDesk、UU 遠程、螢幕共享）| 滑鼠能動，看得到系統游標 |
| 多螢幕 | 不同倍率，貓跨在交界 | 大小與清晰度正確。跨界時可能只在一邊看得到 |
| 真的忙碌游標 | 等某個 app 沒回應 | 貓做「載入中」，不會同時看到兩個游標 |

**已知限制**：預設貓會出現在截圖和錄影裡；用「截取單一視窗」時可能選到標記視窗，沒試過；播放器用自己的方式全螢幕（沒有另外開一個桌面空間）時，貓不會收起。
