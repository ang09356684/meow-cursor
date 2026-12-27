# Windows 版要怎麼做

這份是給**在 Windows 電腦上接手的 Claude** 看的，只有這個 repo 也能開始做。

**現況：看第 4 節的進度表。** 執行方法在第 5 節。Windows 的部分依微軟文件整理，實測過的寫在第 4 節的測試紀錄；標「待測」的還沒確認。

最短的說法：貓的長相和動作照搬算法，視窗、游標和控制面板重做。先做一個只有貓、沒有面板的小程式，確認游標不會不見，才做完整版。

## 1. 開始前

使用者在 Windows 上 clone 之後，對 Claude 說：

> 讀 docs/09_mac_windows.md，從進度表還沒完成的那一步開始做。

Claude 先做這些：

1. 用 `winver` 看 Windows 版本，看處理器是 x64 還是 ARM，記到第 4 節的測試紀錄。
2. 裝 .NET 10 SDK：`winget install Microsoft.DotNet.SDK.10`，重開終端機後用 `dotnet --version` 確認。
3. 依序讀這些，其他做到那一步再讀：
   - [02_architecture.md](02_architecture.md)：檔案分工、座標、花紋格式
   - [08_desktop.md](08_desktop.md)：Mac 版怎麼藏游標、讀滑鼠、省電，Windows 要做到一樣的效果
   - `Sources/CatCursor/Contracts.swift`：滑鼠狀態進去、貓的樣子出來，兩邊共用這個介面

**Windows 上跑不了 Mac 版。** `Sources/` 的 Swift 程式和 `scripts/` 都只能在 Mac 執行，在這裡是拿來讀的。長相看 `docs/images/`、README 和 `windows/golden/` 的圖。

### 規則

- 用繁體中文跟使用者說話；程式和 commit 訊息用英文。
- 只改 `windows/`、這份文件，和 README 裡跟 Windows 有關的部分。不改 `Sources/`、`cats/`、`my-cats/`、`locales/`；需要改就先問。
- 看得到的名稱每種語言都只叫 **Meow Cursor**，不翻譯。
- app 裡不附任何貓，第一次打開引導做第一隻。`my-cats/` 是作者自己的貓，可以拿來測試，不要打包進去。
- push、發佈新版本、改寫 git 歷史之前都要先問使用者。
- repo 是公開的。commit 前確認沒有電腦帳號名稱、信箱、個人路徑；執行檔也要查，Mac 版就曾經把原始碼路徑包進去。

### 跟 Mac 那邊怎麼配合

兩邊的對話不用互通，靠 repo 就夠了。

- 開始前先 `git pull`。Windows 的工作放在 `windows` 分支，做完一步再問使用者要不要併進 `main`。
- **每完成一步就更新第 4 節的進度表和測試紀錄，跟程式一起 commit。** 換一個對話、換一台電腦，都從那裡接手。
- 比對用的標準答案只有 Mac 能產生，已經放在 `windows/golden/`。Mac 版的動作或畫法改了，才要請 Mac 那邊用 `scripts/golden.sh` 重做。

## 2. 已經決定的事

| 項目 | 決定 |
|---|---|
| 給誰用 | 公開給別人用，放在同一個 repo 和下載頁。Mac 版不受影響 |
| 程式語言 | C#（.NET 10，支援到 2028 年 11 月），面板用 WPF |
| 支援的版本 | 以 Windows 11 為主。測試電腦是 Windows 10 的話也支援；它的一般支援已在 2025 年 10 月結束 |
| 用照片做新貓 | 不做。那個工具靠 Apple 的影像辨識，在 Mac 做好再把 `.meowcat` 傳過來 |
| 簽章 | 目前（0.4）沒有簽章。第一次打開會跳出 SmartScreen 警告，README 有寫怎麼按 |
| 安裝檔 | 不做 `setup.exe`，只放 zip（使用者 2026-12-27 決定） |

**為什麼用 C#**：

| | C#（.NET） | Go | Swift |
|---|---|---|---|
| 控制面板 | WPF 現成：滑桿、預覽、檔案視窗、自訂外觀 | 沒有官方的介面套件，針織風格的面板要自己畫 | 在 Windows 上幾乎沒有選擇 |
| 畫貓（Direct3D、DirectComposition） | 有現成套件 `Vortice.Windows` | 沒查到現成的，要自己接 | 要自己接 |
| 骨架的向量計算 | 內建 `System.Numerics` | 要自己寫或找套件 | `simd` 只有 Apple 有 |
| 下載檔大小 | 較大：要包進 .NET，別人的 WPF 專案約 70–80 MB | 較小，這是 Go 的優點 | 沒查 |

這個程式大部分的工作是畫圖和面板，所以選 C#，代價是下載檔較大。

## 3. 程式放哪裡、怎麼打包

```
windows/
  MeowCursor/          主程式：貓、面板、系統匣
  MeowCursor.Guard/    看守程式：主程式不見或卡死時還原游標
  MeowCursor.Core/     動作、骨架、毛色、貓咪檔，不碰 Windows 的功能
  MeowCursor.Tests/    單元測試；第 2 步起也跟 Mac 版比對
  check-guard.ps1      用真的程式檢查看守程式
  package.ps1          打包 zip 並檢查，放在 dist/
  package/             zip 裡的說明和授權文字
  golden/              Mac 版的標準答案，已經有了
```

- 翻譯和貓咪檔直接讀 repo 裡的同一份，不要複製。
- 編成 64 位元，跟電腦的處理器一致（x64 或 ARM64）。
- 執行檔要包含 .NET，別人不用另外安裝。WPF 不支援縮減（trimming），只能壓縮。
- 發佈的 zip 用 GitHub Actions 的 Windows 電腦打包，公開的 repo 免費。設定在 `.github/workflows/windows.yml`：測試和打包同時跑，只打包、不發佈，zip 在那次執行的頁面下載。**發佈用 GitHub 做的那一份**，下載後先檢查再放到 Releases。

### 打包

```
powershell -ExecutionPolicy Bypass -File windows\package.ps1
```

約一分半。**要自己用的話，打開 `windows\dist\Meow Cursor\MeowCursor.exe`**，這是解壓縮好的同一份；`bin\` 裡的是開發用的，不要拿來用。

解壓縮後只有 `MeowCursor.exe`、`MeowCursor.Guard.exe`、`runtime\`、`licenses\` 和 `README.txt`。

- `runtime\` 是電腦上裝的 .NET，原封不動複製過去，只拿掉用不到的語言。兩支程式只會找這裡（`AppHostRelativeDotNet`），不會用到別人電腦上的版本。**發佈前先更新 .NET SDK**，才會帶到最新的安全性修正。
- 版本號在 `windows/Directory.Build.props`。功能跟 Mac 版一樣時用同一個號碼。
- 最後會從 zip 解壓縮、真的啟動幾秒再關掉，畫面上會看到面板閃過。沒通過就不留下 zip。
- 目前只打包 x64。ARM64 編得過，但沒有電腦可以試，所以不發佈。

## 4. 步驟與進度

每一步都完成才做下一步。做完把「進度」改成日期和 commit。

| 步驟 | 做什麼 | 對照 Mac 版的檔案 | 怎樣算完成 | 進度 |
|---|---|---|---|---|
| 1. 原型 | 一隻跟著滑鼠的貓，可以只是一張圖。沒有面板和動作 | `Desktop*.swift` | 第 5 節的清單由使用者試過，4 到 8 全部通過 | 2026-12-26 完成。使用者委託 Claude 自己驗證：4 到 8 和 11 在真的藏住游標時自動測過。真的 UAC 和鎖定畫面還沒人試，見測試紀錄 |
| 2. 動作 | 搬行為、動作、骨架、體型 | `Contracts`、`Brain`、`Animations`、`Pose`、`Rig`、`Physique`，見 [04_rig.md](04_rig.md)、[07_motion.md](07_motion.md) | 同一段滑鼠輸入，結果跟 Mac 版相同（第 6 節） | 2026-12-26 完成，程式在 `MeowCursor.Core/Motion/`，檔名和 Mac 版對應 |
| 3. 畫法 | 貓、花紋貼圖、點擊標記、特效。Metal 改寫成 HLSL | `Shader`、`Renderer`、`Coat`、`CoatTemplates`、`Marker`、`Effects`，見 [05_base_coats.md](05_base_coats.md)。貼圖外側留給圓頭的那幾段也要做，見 [12_paint_coat.md](12_paint_coat.md) 第 4 節 | 13 種毛色和黑糖、粉圓，跟 Mac 版的圖並排看不出差別 | 2026-12-27 完成，程式在 `MeowCursor/Drawing/`；shader 是 `Cat.hlsl`，建置時就編好 |
| 4. 桌面整合 | 把 2、3 接到原型上：按鍵、滾輪、音量鍵、忙碌、多螢幕、縮放、鎖定、省電 | `Desktop*.swift`，見 [08_desktop.md](08_desktop.md) | 15 種動作在真的電腦上都觸發得到 | 2026-12-27 完成，程式在 `MeowCursor/Desktop/`。14 種用模擬的滑鼠操作觸發過；「喵」要調音量，電腦 A 沒有音效裝置，還沒試 |
| 5. 控制面板 | 三個分頁、用畫筆畫花紋、新增貓咪、第一次打開的引導、匯入匯出、七種語言 | `Panel*.swift`、`CoatSkin`、`CoatPaint`，見 [06_control_panel.md](06_control_panel.md)、[10_languages.md](10_languages.md)、[11_share_cats.md](11_share_cats.md)、[12_paint_coat.md](12_paint_coat.md) | `my-cats/` 的四個檔匯入後長得跟 Mac 版一樣；Windows 匯出的檔，Mac 也讀得進去 | 2026-12-27 完成，程式在 `MeowCursor/Panel/` 和 `MeowCursor.Core/Panel/`、`Coats/`、`Settings/` |
| 6. 發佈 | 打包 zip、更新 README | `scripts/build.sh` | 一個沒裝過的人，照 README 能自己裝好、用、結束 | 2026-12-27 完成，併進 `main`，zip 加在 [v0.2 下載頁](https://github.com/ang09356684/meow-cursor/releases/tag/v0.2)，跟 Mac 版同一頁。0.3 也一樣，在 [v0.3 下載頁](https://github.com/ang09356684/meow-cursor/releases/tag/v0.3) |

**Mac 版後來追加的功能，Windows 版也要做**（`git pull` 之後看這裡；已經做完的步驟要回頭補，做完在日期後面寫「Windows 已做」）：

| 日期 | 追加了什麼 | 在哪一步做 | 說明 |
|---|---|---|---|
| 2026-12-27，Windows 已做 | 用畫筆直接在貓身上畫花紋：選顏色和粗細、轉動、拉近、復原、清掉，匯出的檔案也包含 | 第 3 步先做貼圖外側留給圓頭的那幾段（`Coat.canvas`、`margins`、`spread` 和 `coat()`），並讀得懂 `brush: true`。第 5 步做畫布和工具 | [12_paint_coat.md](12_paint_coat.md)。先做貼圖那一段，之後就不用重做第 3 步 |
| 2026-12-27，Windows 已做 | 往上走停下後，背對觀眾 3 秒才轉回來（原本 1.1 秒）。坐、理毛、趴、睡都往後約 2 秒：4、9、16、25 秒 | 第 2 步 | `Brain.lookAway`、`updateYaw()`、`sitAt` 等四個秒數。`windows/golden/` 已經重做，用新的比對 |
| 2026-12-27，Windows 已做 | 左右眼可以不同色：點「眼睛」後選兩眼、左眼、右眼。毛色檔多一個選填的 `eyeR` | 第 3 步畫得出來；第 5 步做按鈕 | `Coat.eyeR`、`Rig` 的 `u[54]`、`Shader` 的 `face()`；面板是 `EyeSide` 和 `Settings.paint`。用 `windows/golden/templates/sample.json` 比對，這隻也有畫筆畫的花紋 |

**測試紀錄**（每次測試加一行，沒過的也要寫）：

| 日期 | 電腦（Windows 版本、處理器、螢幕、縮放） | 測了什麼 | 結果 |
|---|---|---|---|
| 2026-12-26 | A：Windows 11 家用版 26H2（26300）、x64、兩個 2560×1440 144Hz、都是 125% | Claude 用腳本測，**沒有藏游標**：視窗不搶焦點、`WindowFromPoint` 穿過貓、貓和紅點的位置 | 通過 |
| 2026-12-26 | A | `windows/check-guard.ps1`，**沒有藏游標**，只確認看守程式有執行還原：主程式被強制結束、主程式卡死、看守程式被強制結束、快速鍵（直接送訊息，沒有真的按鍵盤）、重複打開、正常結束 | 全部通過。強制結束後 0.05 秒還原，卡死約 5 秒後還原，看守程式 0.1 秒內重開 |
| 2026-12-26 | A | 使用者移動滑鼠時，Claude 用腳本量 20 秒紅點和滑鼠的距離，**沒有藏游標** | 95% 以上的時間是 0 像素，最多 38 像素。手感和清單第 2 項還沒由使用者確認 |
| 2026-12-26 | A | **真的藏住游標**，用桌面複製（Desktop Duplication）讀「Windows 有沒有在畫游標」：清單 4、5、6、7 | 通過。正常結束 0.1 秒、強制結束 0.03 秒、卡死 5.1 秒後游標回來；看守程式被結束時游標先回來，0.1 秒後換新的看守程式再藏 |
| 2026-12-26 | A | 同上：兩支程式同時被強制結束，沒有任何程式幫忙 | **Windows 自己把游標還原了**。所以看守程式主要是防卡死 |
| 2026-12-26 | A | 同上：清單 8。用 `SwitchDesktop` 切到另一個桌面代替 UAC（機制相同，但不是真的 UAC） | 那個桌面上 0.05 秒內有游標，切回來後再藏起來 |
| 2026-12-26 | A | 同上：清單 11，只試開始功能表 | 貓會被蓋住，這時系統游標會出現；離開後再藏起來 |
| 2026-12-26 | A | 同上：7 種游標形狀（箭頭、文字、左右、上下、手指、十字、忙碌） | 藏起來後 `GetCursorInfo` 仍讀得到形狀。文字、縮放、十字只畫原本的形狀，不畫紅點 |
| 2026-12-26 | A | 閒置用量（發佈版） | 主程式單核約 0.4%、79 MB；看守程式約 0.1%、24 MB |
| 2026-12-26 | A | 第 2 步，`dotnet test`：三種體型各 4,380 格、294 組骨架，跟 `windows/golden/` 比 | 通過。動作名稱每一格都相同，沒有差一格的情況；位置和姿勢最多差 0.00005，骨架最多差 0.0002 |
| 2026-12-27 | A | 第 3 步，`dotnet test` 用軟體繪圖跟 `windows/golden/` 的圖比：15 隻貓各 4 個角度、15 種動作、3 隻貓的花紋貼圖 | 通過。貓的圖平均每個色階差 0.002 以內（滿分 255），等於看不出差別；花紋貼圖差 0.22 以內。並排的圖在 `windows/TestResults/compare/` |
| 2026-12-27 | A | 標記、毛線球、6 種特效、6 種語言的「喵！」 | 沒有標準答案圖，對照 README 的動畫看過，樣子一致，也沒有超出畫布。圖在 `windows/TestResults/art/` |
| 2026-12-27 | A | 第 4 步，**真的藏住游標**，用程式模擬滑鼠：移動、左中右鍵、拖曳、滾輪、輕晃、用力晃、忙碌游標、放著不動 35 秒、醒來 | 14 種動作全部觸發，期間 Windows 都沒有在畫游標 |
| 2026-12-27 | A | 換成正式的貓之後重測清單 4 到 7 | 通過，時間跟原型一樣 |
| 2026-12-27 | A | 用量（發佈版，大小 100%） | 單核：一直移動 5%、站著 2.5%、睡著 1.8%；GPU 約 3%；記憶體 110 MB。啟動到貓出現約 0.25 秒 |
| 2026-12-27 | A | 第 5 步，用程式按過每個按鈕，再用真的滑鼠拖曳：三個分頁、六種語言、深色、最小的視窗、第一次打開、新增、改名、刪除、暫停、把檔案拖進面板、用鍵盤操作 | 通過。`my-cats/` 四隻都匯入過，讀進來再寫出去，每個數字都相同 |
| 2026-12-27 | A | 追加的三項：`dotnet test` 跟新的 `windows/golden/` 比，含左右眼不同色又有畫筆花紋的 `sample` | 通過。16 隻貓平均每個色階差 0.002 以內 |
| 2026-12-27 | A | 畫花紋：三種體型、六個角度點 575 個地方；同一塊來回畫 400 筆 | 5 個地方差一點點；花紋穩定在 96 塊，跟 Mac 版相同。每動一下中位數 1.1 ms |
| 2026-12-27 | A | **真的藏住游標**，重測清單 4 到 8、11 和 14 種動作（新的秒數） | 通過。正常結束 0.08 秒 |
| 2026-12-27 | A | 記憶體（工作集）：只有貓、打開面板、關掉面板 | 109、269、220 MB。開關兩次沒有越用越多 |
| 2026-12-27 | A | 開機自動啟動：第一次打開就登記、關掉、搬資料夾、在工作管理員關掉、自己編譯的版本不登記 | `dotnet test` 通過，用另外的登錄位置測，沒有真的重新開機 |
| 2026-12-27 | A | 第 6 步，`package.ps1`：從 zip 解壓縮到有空白和中文的資料夾，檔案標成「從網路下載」，啟動、結束 | 通過。zip 68 MB，用的是自己帶的 .NET，執行檔裡沒有個人路徑和作者的貓 |
| 2026-12-27 | GitHub 的 `windows-latest`，沒有顯示卡 | 第一次在別台電腦上跑：全部測試、打包、從 zip 啟動 | 第一次有 2 項沒過：一項是測試的計時器太晚跑；另一項是壓在上限的貓檔要畫 3.2 秒，所以把 `MaxClipping` 收緊成四分之一。修好後 184 項全過，zip 也能啟動 |
| 2026-12-27 | A | 降低用量，新舊版用同一條模擬路線比（發佈版，大小 100%，占一個核心） | 有顯示卡：移動 4.0 → 3.6%、坐著 2.2 → 1.4%、睡著 2.4 → 0.8%。用 CPU 畫：移動 331 → 79%、坐著 292 → 54%、睡著 50 → 3.5%。啟動 CPU 605 → 440 ms，貓出現 404 → 330 ms。私有記憶體 113 → 65 MB |
| 2026-12-27 | A | 同上，有沒有變樣：`dotnet test` 206 項、`check-guard.ps1`；另外比對新舊版的圖，6 種體型 × 15 種動作 × 2 個角度，還有 396 張特效 | 全部通過。貓平均每個色階差 0.014，特效完全相同。移動中各錄 40 張，沒有殘影 |
| 2026-12-27 | A | 全螢幕看影片時收起貓、截圖時不拍到貓：用一個蓋滿螢幕的測試視窗，模擬播放、暫停、離開全螢幕，並截圖數像素 | 通過。沒播放時貓在，播放時收起，暫停和離開全螢幕都會回來；打開截圖開關後圖裡沒有貓。`dotnet test` 235 項、`check-guard.ps1` 全部通過 |
| 2026-12-27 | A | 使用者實際試：截圖開關、推控制面板的滑桿、拖檔案 | 都沒問題。推滑桿時紅點外面的圈會擋住，已拿掉 |
| 2026-12-27 | A | 真的瀏覽器的全螢幕影片：使用者用 Chrome 看影片，另外用 Edge 放測試影片 | 通過。開始播約 0.2 秒收起，暫停約 0.3 秒回來，離開全螢幕約 0.4 秒回來。暫停後兩個瀏覽器都會馬上放掉「螢幕不要關」 |
| 2026-12-27 | A | 點擊記號「箭頭」：在真的程式裡切換雷射點和箭頭，讀 `GetCursorInfo` | 通過。選箭頭約 30 ms 內系統指標回來，換回雷射點又藏起來 |
| 2026-12-27 | A | 加了箭頭、簡體中文之後：`dotnet test` 251 項、`check-guard.ps1`，並看過簡體中文三個分頁和「喵！」的圖 | 全部通過。`check-guard.ps1` 以前偶爾會誤報失敗，因為 Windows 會重複使用程式編號，記錄檔裡舊的同編號紀錄被當成這次的；改成只看這次啟動之後的紀錄，連跑 20 輪都通過 |
| 2026-12-27 | A | 項圈和鈴鐺：跟 `collar.png` 的 10 格比，骨架跟 `collar.json` 比；另外用 8 種體型 × 15 種動作 × 3 個時間點 × 6 個方向，比省略計算和不省略的圖 | 平均每個色階差 0.01–0.03。2160 張裡最差的一張約 10 個像素不同，都在輪廓邊緣。`dotnet test` 263 項全部通過 |
| 2026-12-27 | A | 沒戴項圈的貓有沒有變慢 | 用 CPU 畫沒有差別（每張約 1.2–1.5 ms）；用顯示卡每張多 2–7 微秒。戴著項圈時，算骨架多 9 微秒 |
| 2026-12-27 | A | 用貓原本沒有的顏色畫花紋 | 正在畫的那一筆會變成洋紅色，放開後才正常（Mac 是放開後也不對）。已修好，並加了測試 |
| 2026-12-27 | A | 放大看大貓：`dotnet test` 280 項；另外在真的面板上用程式按按鈕、送滾輪，不用顯示卡 | 全部通過。放到最大時面板最慢 23 ms 回應。右鍵拖曳、觸控板兩指張開還沒有人實際試過 |
| 2026-12-27 | A | 背對時慢慢轉、呼嚕時踏步：跟新的 golden 逐格比，另外把 `scripts/check/main.swift` 的檢查搬過來（`BehaviourTests.cs`，三種體型） | `dotnet test` 292 項全部通過。13,680 格最多差 0.00003。點擊點沒有被擋住（忙的時候 1/180，跟 Mac 一樣），呼嚕時腳最多滑 0.012 |

**還沒試過的**（需要人操作，或電腦 A 沒有那個設備）：觸控板兩指在瀏覽器裡捲動時貓會不會滾成球、瀏覽器以外的播放器的全螢幕影片、網頁影片的進度條、以系統管理員執行的視窗上看不看得到指標、從網頁下載時防毒會不會誤報、真的「允許變更」畫面和鎖定畫面、睡眠、切換使用者、縮放比例不同的螢幕、獨佔全螢幕的遊戲、用音量鍵讓貓喵、觸控板捲動、用輸入法打貓的名字、螢幕報讀、從網頁下載後第一次打開的「Windows 已保護您的電腦」（只看過另一種「無法確認發行者」的警告，按「執行」後正常）、Windows 10、ARM 電腦。七種語言裡只有 Windows 才有的句子（`MeowCursor.Core/Text/windows/`）是 Claude 寫的，沒有請母語的人看過。

## 5. 第 1 步：原型

### 要有的功能

- 透明、永遠在最上層、點擊會穿過去的視窗，貓的圖跟著滑鼠。
- 藏住系統游標。先試 `MagShowSystemCursor(FALSE)`（要先呼叫 `MagInitialize`）；藏不住，或看守程式沒辦法幫忙還原，才改用 `SetSystemCursor` 換成空白游標。
- 系統匣圖示，可以暫停和結束。

### 怎麼執行

```
cd windows
dotnet test --project MeowCursor.Tests -p:Platform=x64
dotnet build MeowCursor -c Release -p:Platform=x64
powershell -ExecutionPolicy Bypass -File check-guard.ps1 -Configuration Release
MeowCursor\bin\x64\Release\net10.0-windows\MeowCursor.exe
```

- 打開後就會藏起系統游標、換成貓。只想看貓、不想藏游標時加 `--test-keep-cursor`；`--test-hang-after <秒>` 會故意卡死；`--test-log-modes` 把每次換動作寫進紀錄；`--test-without-card` 假裝沒有顯示卡，用 CPU 畫；`--test-data <資料夾>` 用另一份設定和貓，不會動到自己的；`--test-dark` 面板用深色。
- 游標不見又沒有程式在跑時，執行同一個資料夾的 `MeowCursor.Guard.exe --restore`。
- `check-guard.ps1` 約 8 秒，不會藏游標。改了 `Safety/`、`Desktop/` 或看守程式就要重跑，跑之前先結束 Meow Cursor。
- 紀錄在執行檔旁邊的 `logs/`：貓和游標每次切換的原因、`CURSORINFO` 的數值、看守程式做了什麼。

### 保護措施：第一版就要有

微軟的文件沒有寫程式當掉後游標會不會自己回來。實測 Windows 11 會，但不能依賴沒寫的行為，所以四層都做：

1. **看守程式**：主程式藏游標之前先開它，確認它在跑才藏。它每秒確認主程式有回應；主程式不見了，或連續 5 秒沒回應，就結束主程式並還原游標。
2. **緊急快速鍵** `Ctrl+Alt+Shift+M`：由看守程式接收，主程式卡死時也有用。按下就結束主程式並還原游標。
3. **還原的動作**一律做兩件：`MagShowSystemCursor(TRUE)`，再用 `SystemParametersInfo(SPI_SETCURSORS)` 重新載入系統游標。
4. **每次啟動先還原一次**，再開始藏。上次沒收好的，重開就會恢復。

### 第一次執行的順序

不要一開始就真的藏游標：

1. 先不藏，只看貓跟不跟得上、點擊穿不穿得過去。
2. 再做一個「藏 10 秒就自動還原」的版本。
3. 執行前先告訴使用者怎麼救：游標不見時按 `Ctrl+Alt+Shift+M`；沒有用就按 `Ctrl+Alt+Del`，用鍵盤登出再登入。
4. 10 秒版沒問題，才做一直藏著的版本，照下面的清單測。

### 測試清單

Claude 看不到游標，也感覺不到手感，所以**由使用者操作、回報結果**，Claude 一次請使用者試一項並記下來。沒試過的不能寫成通過。

| # | 怎麼試 | 通過的樣子 |
|---|---|---|
| 1 | 在桌面、瀏覽器、檔案總管、文字輸入框之間移動 | 只看得到貓，看不到系統游標，也不會閃 |
| 2 | 快速來回甩滑鼠 | 貓跟得上，不會明顯慢一拍 |
| 3 | 點按鈕、選文字、拖視窗、按右鍵 | 跟沒開程式時一樣，點到的是貓下面的東西 |
| 4 | 從系統匣結束 | 游標馬上回來 |
| 5 | 用工作管理員強制結束主程式 | 2 秒內游標回來 |
| 6 | 讓主程式故意卡住（測試版放一個按鈕） | 約 6 秒內游標回來 |
| 7 | 先強制結束看守程式，再強制結束主程式 | 主程式發現看守程式不見就重開它。兩個都不見時，重新打開程式後游標恢復 |
| 8 | 跳出「是否允許此應用程式變更」的畫面 | 那個畫面上有正常的游標可以按，關掉後貓回來 |
| 9 | 鎖定再解鎖、睡眠再喚醒、切換使用者 | 鎖定畫面有游標，回來後貓還在 |
| 10 | 兩個縮放比例不同的螢幕之間移動 | 貓的大小合理，位置不會偏 |
| 11 | 打開工作管理員、開始功能表、右下角的通知 | 貓沒有被蓋住；被蓋住的話，至少看得到系統游標 |
| 12 | 全螢幕影片和遊戲 | 不影響操作；貓畫不上去時，看得到系統游標 |

**4 到 8 有任何一項沒過，就不往下做**，先換做法。其他項目沒過，記下來，問使用者要修還是當成已知限制。

## 6. 怎麼確認跟 Mac 版一樣

行為只有一個入口和一個出口：每一格的滑鼠狀態進去（`InputFrame`），貓的姿勢、位置、方向、動作和特效出來（`CatFrame`）。所以可以拿同一段滑鼠輸入，比兩邊每一格的數字。

標準答案已經放在 `windows/golden/`，格式見 [那裡的說明](../windows/golden/README.md)：

- 動作：一段 76 秒的假滑鼠，每一格的輸入和輸出，有三種體型。
- 骨架：幾百組姿勢，和 `Rig` 算出來的點。
- 畫法：每種毛色、每種動作的圖，還有 13 種基本毛色的 JSON。

比對方法：

- 位置和姿勢差 0.01 以內、動作名稱相同就算通過。浮點數的算法不完全一樣，動作切換差一格可以接受；差更多就要找原因，不要直接放寬標準。
- 圖用並排看的，不要求每個像素相同。
- 以後 Mac 版改了動作，在 Mac 用 `scripts/golden.sh` 重做標準答案，Windows 的測試沒過就知道哪裡要跟著改。

容易弄錯的地方：

- **上下方向相反**：Mac 的 y 往上，Windows 往下。只在讀滑鼠和放視窗這兩個地方轉換，中間的算法不要改。
- **長度單位**：算法裡都是 pt。Windows 的像素要先除以那個螢幕的縮放倍率。
- **眨眼的間隔**：`Brain.updateBlink` 用固定種子的亂數，乘法要讓 64 位元自然溢位（C# 的 `unchecked`、`ulong`），兩邊才會同時眨眼。
- **矩陣和旋轉的順序**：Mac 的 `simd` 是直行優先、向量放右邊；`System.Numerics` 是橫列優先、向量放左邊。

## 7. 哪些可以沿用

| 內容 | Windows 能不能用 |
|---|---|
| `.meowcat` 貓咪檔、`cats/*.json` | 直接讀，兩邊可以互傳。讀檔的檢查（大小、點數、座標範圍）也要照搬，見 [11_share_cats.md](11_share_cats.md) |
| 13 種基本毛色 | 直接讀 `windows/golden/templates/` 的 JSON |
| 七種語言的翻譯 | 內容直接用，要寫一個讀 `locales/*.lproj/Localizable.strings` 的程式。提到螢幕上方選單列的句子要換成 Windows 的說法 |
| 動作、行為、骨架、體型（約 1,100 行） | 算法照搬，`simd` 換成 `System.Numerics` |
| 貓的畫法（`Shader.swift`） | 算法照搬，從 Metal 改寫成 HLSL |
| 花紋貼圖、點擊標記、特效 | 資料和算法照搬，用 Direct2D 重寫 |
| 透明視窗、藏游標、讀滑鼠 | 重做，見第 8 節 |
| 控制面板 | 重做，版面和顏色的算法照搬 |

## 8. 系統功能對照

| 項目 | Mac（現在的做法） | Windows（預計做法） | 差在哪裡 |
|---|---|---|---|
| 透明視窗 | 無邊框 `NSPanel` ＋ Metal 圖層 | Win32 視窗 ＋ DirectComposition，畫布用 `CreateSwapChainForComposition` | 兩邊都能做半透明邊緣 |
| 點擊穿過貓 | `ignoresMouseEvents` | `WS_EX_LAYERED` ＋ `WS_EX_TRANSPARENT` | 效果相同 |
| 永遠在最上層 | 視窗層級設在系統游標旁，高於選單、Dock 和全螢幕 app | `WS_EX_TOPMOST` | Windows 沒有「游標層」。選單和提示用重新置頂解決；開始功能表、通知中心在更高的一層（`GetWindowBand`），蓋住時改顯示系統游標 |
| 藏系統游標 | 私有功能 `SetsCursorInBackground` ＋ `CGDisplayHideCursor` | `MagShowSystemCursor(FALSE)`，Windows 8 以上 | Windows 是公開功能，比較穩。備案是 `SetSystemCursor` 換成空白游標 |
| 程式異常結束後還原游標 | 系統自動還原，已實測強制結束也會 | 實測 Windows 11 會自動還原，微軟文件沒寫，所以還是另外開一支看守程式負責還原（見第 5 節） | 效果相同。Windows 10 還沒測 |
| 程式卡死時還原游標 | 背景計時器發現沒回應就結束自己（`DesktopGuard.swift`） | 看守程式發現沒回應就結束主程式，再還原游標 | Windows 多一支看守程式 |
| 判斷游標形狀 | 讀出圖片，跟已知的圖比對 | `GetCursorInfo` 取得代號，跟系統游標比對 | Windows 較簡單。實測藏起來之後仍讀得到 |
| 判斷系統忙碌 | 彩色轉圈沒有代號，靠顏色特徵判斷 | 忙碌 `IDC_WAIT`、背景執行 `IDC_APPSTARTING` | Windows 較準 |
| 滑鼠位置 | `NSEvent.mouseLocation`，原點在左下、y 往上 | `GetCursorPos`，原點在左上、y 往下 | y 要反過來，否則上下顛倒 |
| 滑鼠按鍵 | 輪詢，加上系統的按鍵計數補漏 | Raw Input（`RIDEV_INPUTSINK`，在背景也收得到） | 不用 `WH_MOUSE_LL`：處理太慢會被系統悄悄移除，程式不會知道 |
| 滾輪 | 全域監聽；觸控板有精細數值 | Raw Input 的滾輪事件 | 數值單位不同，捲動速度要重調 |
| 音量鍵 | CoreAudio 屬性監聽 | `IAudioEndpointVolumeCallback` | 效果相同。兩邊換輸出裝置都要重新掛上 |
| 更新節奏 | `CADisplayLink`，跟著滑鼠所在的螢幕 | 跟著 DXGI 或 DWM 的畫面更新 | 待測：會不會比游標慢一格 |
| 螢幕縮放 | 倍率通常是 1 或 2 | 125%、150% 等，每個螢幕可以不同；用 Per-Monitor V2 與 `WM_DPICHANGED` | 描邊粗細和視窗大小要跟著倍率重算 |
| 鎖定、切換使用者 | 系統通知，加上每 0.5 秒查一次 | `WTSRegisterSessionNotification` | 效果相同 |
| 常駐圖示 | 選單列 | 右下角系統匣 | 位置不同，功能相同 |
| 設定存在哪裡 | `UserDefaults`（`local.catcursor`） | `%APPDATA%\MeowCursor` 裡的設定檔 | 兩邊不會自動同步 |
| 自己新增的貓 | `~/Library/Application Support/CatCursor/cats` | `%APPDATA%\MeowCursor\cats` | 檔案格式相同，可以直接複製；`.meowcat` 也是同一種格式，兩邊可以互傳 |
| 下載檔 | zip 裡是 `.app`，沒有公證，第一次要到系統設定允許 | zip 裡是資料夾，打開 `.exe`，不用安裝 | 兩邊沒有正式簽章都會跳出安全警告，README 要寫怎麼允許 |

### 改了 Mac 的檔案，Windows 要改哪裡

| Mac（`Sources/CatCursor/`） | Windows（`windows/`） |
|---|---|
| `Contracts`、`Brain`、`Animations`、`Pose`、`Rig`、`Physique` | `MeowCursor.Core/Motion/`，檔名大多相同；`Rig.swift` 裡的 `Collar` 是 `Collar.cs`；`Brain` 拆成 `Brain`、`Brain.Input`、`Brain.Place`，`Animations` 是 `Anim` 和 `Anim.Rest` |
| `Shader.swift` | `MeowCursor/Drawing/Cat.hlsl`。身體的尺寸或形狀有改，`MeowCursor.Core/Motion/RigReach.cs` 也要一起改，不然貓會缺一塊；`dotnet test` 的 `ThriftTests` 會抓到。加了新的東西還要改 `RigChange.cs`，不然會動了卻沒有重畫 |
| `Renderer.swift` | `MeowCursor/Drawing/CatRenderer.cs`、`CoatTextures.cs` |
| `Coat.swift` | `MeowCursor.Core/Coats/Coat.cs`、`CoatOutline.cs`、`CoatLook.cs`，畫貼圖在 `MeowCursor/Drawing/CoatTextures.cs` |
| `CoatTemplates.swift` | 不用改。讀 `windows/golden/templates/`，在 Mac 跑 `scripts/golden.sh` 就會更新 |
| `CoatSkin.swift`、`CoatPaint.swift` | `MeowCursor.Core/Coats/CoatSkin.cs`、`CoatSkin.Dab.cs`、`CoatBrush.cs`、`CoatArea.cs` |
| `CatFile.swift`、`CatLibrary.swift` | `MeowCursor.Core/Coats/CatFile.cs`、`CatLibrary.cs`、`CoatEdit.cs`；設定在 `MeowCursor.Core/Settings/` |
| `Marker.swift`、`Effects.swift` | `MeowCursor/Drawing/MarkerArt.cs`、`EffectArt.cs` |
| `Desktop*.swift` | `MeowCursor/Desktop/`、`Safety/`、`MeowCursor.Guard/`。做法不同，只對照行為 |
| `Panel*.swift`、`ControlPanel.swift` | `MeowCursor/Panel/`；不碰畫面的算法在 `MeowCursor.Core/Panel/`。`PanelZoom.swift` 是 `PanelLens.cs`、`PanelStage.Zoom.cs` 和 `ZoomButtons.cs` |
| `App.swift` | `MeowCursor/Program.cs`、`Tray/TrayApp.cs` |
| `Settings.swift` | `MeowCursor.Core/Settings/`，存檔在 `MeowCursor/Panel/SettingsStore.cs` |
| `Startup.swift` | `MeowCursor/StartupEntry.cs`。`locales/` 的 `startup.*` 是 Mac 的說法，Windows 用自己的蓋掉；`startup.move` 只有 Mac 會用到 |
| `L10n.swift` | `MeowCursor.Core/Text/` |
| `PhotoCoat*.swift`、`Preview.swift`、`ReadmeArt.swift`、`Sim.swift` | 沒有搬。只在 Mac 做新貓、截圖和產生標準答案 |
| `locales/`、`my-cats/`、`windows/golden/` | 兩邊讀同一份。提到 Mac 操作的句子，Windows 另外寫在 `MeowCursor.Core/Text/windows/`，七種語言都要改 |

### Windows 版跟 Mac 版不一樣的地方

| 項目 | Windows 版 | 為什麼 |
|---|---|---|
| 連按兩下 `.meowcat` | 沒有登記，要拖進面板、按「匯入…」，或把檔案拖到 `MeowCursor.exe` 上 | 不用安裝的程式不該改使用者的系統設定 |
| 開機自動啟動 | 預設打開，在右鍵選單和「試試動作」頁可以關掉。Mac 版也有，規則一樣，做法不同（`Startup.swift`） | 使用者要求的。寫在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`，見 `StartupEntry.cs`；在工作管理員關掉的也會尊重。自己編譯的版本不會主動登記 |
| 放大看大貓 | 滾輪放大、縮小，觸控板兩指張開也會變成滾輪；放大後左鍵上下拖是移動、左右拖是轉動（`StageDrag.cs`），右鍵可以往任何方向拖；Ctrl＋、Ctrl－、Ctrl 0。畫花紋時滾輪也是放大，不再是轉動，要轉就拖貓旁邊的空白處 | 觸控板兩指滑和滑鼠滾輪分不出來，所以都當成放大。Mac 的兩指滑是移動 |
| 放大後畫得慢 | 畫大貓最多用一半的時間（`StageView.ShortestWait`） | 沒有顯示卡時，放大 8 倍一張要 22 ms（電腦 A），沒放大是 4 ms。有顯示卡都不到 1 ms |
| 復原 | Ctrl+Z | |
| 匯入的檔案多兩個上限（`CatFile.MaxStripes`、`MaxClipping`） | 特別寬又特別長的條紋、特別多層的遮罩會被拒絕 | Direct2D 畫這種圖要十幾秒，看守程式會以為主程式卡死。上限是現有的貓的二十倍以上 |
| 設定檔壞了 | 改名成 `settings.json.damaged` 留著，再從預設值開始 | 不會弄丟畫過的花紋 |
| 少畫一點 | 畫面跟上一張差不到 1/4 像素就不重畫（`RigChange.cs`）；有特效時貓沿用上一張，只重畫特效；碰不到貓的像素和部位不算（`RigReach.cs`）；花紋貼圖只留用得到的大小 | 沒有顯示卡的電腦要用 CPU 畫，差別很大。樣子和順暢度不變 |
| 全螢幕看影片時收起貓 | 滑鼠所在的螢幕被視窗蓋滿，而且有程式要求「螢幕不要關」（`SystemProbe.IsWatchingVideo`、`WindowLook.cs`）。每 0.5 秒看一次 | Windows 不說是哪個程式要求的，所以放映簡報、全螢幕開會、旁邊螢幕在播影片、用工具讓螢幕常亮時，全螢幕工作也會收起貓。先接受。桌面和 Alt+Tab 選視窗的畫面也蓋滿螢幕，但不算 |
| 點擊記號選「箭頭」 | 不藏系統指標（`CatLook.HidesSystemCursor`），貓照樣走在旁邊，點擊只畫漣漪。系統指標還沒回來以前先畫雷射點（`MarkerRules.Shown`） | 任何時候都要看得到一個指標 |
| 截圖時不拍到貓 | `SetWindowDisplayAffinity`，設定鍵 `capture`，預設關。Windows 10 2004 以前沒有這個開關 | 更舊的 Windows 會在截圖裡留一塊空白 |
| 什麼時候畫毛線球 | 按下時是一般箭頭，不在自己的面板上，也不是在拖檔案、圖片、文字，才畫（`CarryWatch.cs`）。按下後到放開為止不會變。不畫毛線球又在推東西時，手指游標外面那一圈也不畫，只留紅點（`MarkerRules.cs`） | 沒有正式的方法知道別人在拖東西，看的是跟著滑鼠的那張圖（`SysDragImage`）和抓住滑鼠的視窗（`CLIPBRDWNDCLASS`）。認不出來時照舊畫 |

## 9. Windows 上做不到或受限的情況

- **系統管理員權限的確認畫面**：Windows 會切到獨立的安全桌面，別的程式畫不上去。這時要讓系統自己的游標正常出現。
- **以系統管理員身分執行的視窗**：一般權限的程式會受限，貓可能被蓋住，或收不到滑鼠動作。待測。
- **獨佔全螢幕的遊戲**：貓可能畫不上去。待測；偵測到時應該自動暫停並還原游標。
- **觸控或手寫筆**：系統會自己把游標收起來（`CURSOR_SUPPRESSED`），貓也要跟著收起來。

## 10. 參考資料

- 視窗：[Window Features](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)、[Windows Composition Engine 的透明視窗](https://learn.microsoft.com/en-us/archive/msdn-magazine/2014/june/windows-with-c-high-performance-window-layering-using-the-windows-composition-engine)
- 游標：[MagShowSystemCursor](https://learn.microsoft.com/en-us/windows/win32/api/magnification/nf-magnification-magshowsystemcursor)、[SetSystemCursor](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setsystemcursor)、[SystemParametersInfo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfoa)、[CURSORINFO](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-cursorinfo)
- 滑鼠：[RAWINPUTDEVICE](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawinputdevice)、[LowLevelMouseProc](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc)
- 音量：[Endpoint Volume Controls](https://learn.microsoft.com/en-us/windows/win32/coreaudio/endpoint-volume-controls)
- 鎖定：[WM_WTSSESSION_CHANGE](https://learn.microsoft.com/en-us/windows/win32/termserv/wm-wtssession-change)
- 螢幕縮放：[High DPI Desktop Application Development](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows)
- 權限：[Security Considerations for Assistive Technologies](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview)、[UAC 設定](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/settings-and-configuration)
- 安全警告：[SmartScreen reputation](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)
- Swift 在 Windows 沒有 `simd`：[SR-9563](https://bugs.swift.org/browse/SR-9563)（動工時要再確認現況）
- .NET：[安裝](https://learn.microsoft.com/en-us/dotnet/core/install/windows)、[支援期限](https://learn.microsoft.com/en-us/dotnet/core/releases-and-support)、[在 Mac 上編譯 Windows 專案](https://learn.microsoft.com/en-us/dotnet/core/tools/sdk-errors/netsdk1100)
- 畫圖：[Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows)（C# 呼叫 Direct3D、Direct2D、DirectComposition 的套件）
- 打包：[WPF 不能縮減檔案（NETSDK1168）](https://learn.microsoft.com/en-us/dotnet/core/tools/sdk-errors/)、[GitHub Actions 計費](https://docs.github.com/en/actions/concepts/billing-and-usage)（公開 repo 的標準機器免費）
- Windows 10：[終止支援](https://www.microsoft.com/en-us/windows/end-of-support)、[延伸安全性更新](https://www.microsoft.com/en-us/windows/extended-security-updates)
