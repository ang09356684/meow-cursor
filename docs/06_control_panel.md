# 控制面板

給接手的人：看完這份，就能改面板的內容、新增一個分頁或一個設定。

用 SwiftUI 寫，視窗原本是 1008×720，這也是最小，可以拉大到 1600×960。從選單列的貓臉選「打開控制面板…」。左邊是針織底和會動的大貓，右邊是紙和各個分頁。

![調整毛色](images/panel-coat.png)

## 有哪些內容

| 位置 | 功能 |
|---|---|
| 左上 | 貓名、暫停或繼續（暫停時指標換回系統原本的） |
| 左中 | 大貓預覽，拖曳可以轉，按鈕可以看四個方向 |
| 左下 | 選貓、「＋」新增。三隻以上只放貓臉。四隻以內全部看得到；更多時用箭頭或滾輪捲動，或把視窗拉寬 |
| 分頁「試試動作」 | 14 個動作貼紙，點了大貓和桌面的貓一起做；大小（50–200%）、點擊記號、特效、休息、截圖時不拍到貓、開機自動啟動（[08_desktop.md](08_desktop.md) 第 4 節）。右上角換語言 |
| 分頁「調整體型」 | 4 種一鍵體型、11 條滑桿。見 [04_rig.md](04_rig.md) |
| 分頁「調整毛色」 | 選要改的顏色 → 常見毛色、色碼或三條滑桿；項圈和鈴鐺；用畫筆畫花紋（[12_paint_coat.md](12_paint_coat.md)）；開關花色；匯出、改名、刪除 |
| 按「＋」之後 | 右邊換成基本毛色清單、名字、新增、匯入、取消。毛色資料見 [05_base_coats.md](05_base_coats.md) |
| 第一次打開 | 右邊直接是「做你的第一隻貓」，見下一節 |
| 選單列 | 換貓、暫停、打開面板、開機自動啟動、語言、結束 |

左右眼可以不同色。點「眼睛」後選兩眼、左眼或右眼，左右是貓自己的左右；色塊照面對面看到的樣子排，所以右眼在左邊：

![左右眼不同色](images/panel-eyes.png)

最後一塊是項圈，選不戴、項圈、加鈴鐺，再挑顏色。沒戴時色塊是虛線框；這時直接挑顏色就會戴上。拿掉再戴回來還是同一個顏色。掛了鈴鐺，右邊才會多一塊「鈴鐺」可以挑顏色。畫花紋時項圈會先拿掉，才不會擋住要畫的地方：

![項圈和鈴鐺](images/panel-collar.png)

![新增貓咪](images/panel-new-cat.png)

- 「＋」只能選基本毛色，不支援照片，因為程式判讀得不夠準。用照片新增見 [03_new_cat.md](03_new_cat.md)。
- 沒有可開關花色的貓（黑糖、粉圓、白貓）不顯示「花色」那一區。
- 只剩一隻貓時沒有「刪除」，因為指標不能沒有貓。用 `--cats` 指定的貓（開發用）不能改名、刪除。刪除前在原地再問一次，不跳系統對話框。
- 檔案存不進去時，右頁下方會說明原因（`PanelNotice`）。
- 桌面的指標是貓，會蓋住指標旁邊，所以顏色名稱寫在上方，不放在滑鼠旁的提示。

### 第一次打開的引導

![第一次打開](images/panel-welcome.png)

app 不附任何貓。`CatLibrary` 發現一隻都沒有時：

1. 先放一隻三花（`CatLibrary.firstPick`）並存檔，指標馬上就是貓，`starter` 記住牠的 id。
2. `AppController` 看到 `starter` 就打開面板，面板直接進新增頁，三花已經選好。標題、說明、按鈕換成引導用的字，取消的位置換成語言按鈕。也可以在這裡匯入別人給的貓（[11_share_cats.md](11_share_cats.md)）。
3. 按「開始」：`adopt()` 用選好的毛色和名字**換掉**那隻三花，id 不變，不會多出一隻。接著到「試試動作」頁。
4. 按 Esc 或點左下的三花：離開引導，直接用三花。之後按「＋」是一般的新增頁。
5. 沒選就關掉視窗：這次再打開還是引導；下次啟動時三花已經是他的貓，不再引導。
6. 已經登記開機自動啟動時，最下面會說明在哪裡關掉。登入時由系統打開的那次不會跳出面板。

### 拉大視窗

- 右邊的紙固定 568 pt 寬（`pageWidth`），多出來的寬度都給左邊：看得到更多隻貓。拉高時大貓跟著變大。
- 左邊的位置都從 `left(room)` 收到的大小算：帶子固定在最下面 188 pt（`PanelKnit.bandHeight`），大貓放在標題和方向按鈕中間。
- 針織底是三小塊接起來的（`KnitCloth`）：上面的素色、下面的帶子、一隻貓頭。顏色照貓的毛色算，換貓或改色時才重畫；拉視窗時只是多接幾塊。
- 大小存在 `Settings.panelSize`，下次打開一樣大；換到比較小的螢幕會縮到放得下。綠色按鈕是放到最大，不是全螢幕。

## 檔案

都在 `Sources/CatCursor/`。

| 檔案 | 負責什麼 |
|---|---|
| `ControlPanel.swift` | 開關視窗、選單列圖示與選單、快速鍵、截圖 |
| `PanelView.swift` | 版面、分頁切換、選貓、新增／改名／刪除的流程、「試試動作」頁 |
| `PanelShape.swift` | 「調整體型」頁、一鍵體型 `PanelPreset`、鈕扣滑桿 |
| `PanelCoat.swift` | 「調整毛色」頁、常見毛色 `CatPalette`、顏色滑桿、輸入框 |
| `PanelPaint.swift` | 畫花紋：畫布的滑鼠操作、筆的圓圈、工具 |
| `PanelNewCat.swift` | 選基本毛色、貓排捲動 `CatStrip`、錯誤訊息 |
| `PanelStage.swift` | 大貓的動作、轉向、鏡頭；全部縮圖的快取 `PanelArt` |
| `PanelMotion.swift` | 動作貼紙清單：名稱、觸發方式、演多久、縮圖取哪一刻 |
| `PanelControls.swift` | 按鈕、開關、大小滑桿的樣式，鍵盤操作 `keyOperable` |
| `PanelCraft.swift` | 毛線、針織、縫線的畫法 |
| `PanelTheme.swift` | 顏色、字級、間距 |
| `PanelIcon.swift` | app 圖示 |

## 設定怎麼傳到桌面的貓

面板不直接碰桌面，只改 `Settings`：

```
面板控制項 → Settings（@Published，改了就存檔）
                 ├→ AppController.apply() → Desktop、Brain   桌面的貓
                 ├→ PanelView                             大貓、貓臉、主題色
                 └→ ControlPanel.refreshItem()            選單列圖示
```

- 貓的清單在 `CatLibrary`，新增、改名、刪除後走同樣的路。
- 畫貓一律用 `settings.dressed(cat)`，它會套上改過的毛色和體型。
- 改體型用 `settings.reshape`，改顏色用 `settings.paint`，開關花色用 `settings.flip`，畫花紋用 `settings.draw`。眼睛有三個名稱：`eye` 兩眼一起、`eyeL` 只改左眼、`eyeR` 只改右眼（`EyeSide`），左右是貓自己的左右。項圈戴不戴用 `settings.wear`（`CollarWear`），顏色是 `settings.paint` 的 `collar` 和 `bell`。跟原本一樣的值會自動拿掉，不留紀錄。這幾個都要傳**還沒套設定**的 `cat`。
- 試播動作是例外：直接呼叫 `play` → `brain.play()`，暫停時只有大貓會動。

## 什麼時候重畫

| 東西 | 存在哪 | 什麼時候重畫 |
|---|---|---|
| 花紋貼圖 | `Renderer.coats` | 顏色、花色開關或畫的花紋變了。全部重畫約 12–16 ms；只有畫的變了就只重畫那幾個部位 |
| 貓臉、動作貼紙 | `PanelArt` | `Coat.style` 變了（體型、毛色、花色開關、眼鼻耳與毛線色） |
| 一鍵體型貼紙 | `PanelArt` | 毛色變了；跟目前體型無關 |
| 基本毛色縮圖 | `PanelArt` | 每次開面板畫一次，一張一張補上 |
| 針織底 | `PanelArt.knit` | 主題色變了 |
| 選單列貓臉 | `ControlPanel.faces` | 停止調整 0.3 秒後 |
| 大貓 | 不存 | 每一幀。發呆 30 fps、有動作 60 fps，視窗被蓋住就停 |

**拖滑桿時**：只有大貓和桌面的貓即時變，貓臉和主題色等放手才換。顏色由 `Throttle` 合併，最多每 0.05 秒重畫一次，最後一次一定會套用。

**記憶體**：每個貓 id 的花紋貼圖約 50 MB（只畫小圖時約 13 MB），`Renderer` 最多留最近 4 套。縮圖一律用 `coat.borrowed()` 借同一個 id 來畫，才不會把大貓的貼圖擠掉；換貓、結束新增、關面板時再呼叫 `renderer.forgetCoats()` 提早放掉。

## 主題色怎麼來

全部由選中的貓算出來（`PanelTheme.init`），新增貓不用另外配色。

| 用在哪 | 來源 |
|---|---|
| 紙 `page` | 底色混牛皮紙色；深色模式是接近黑的主色 |
| 左邊針織 `knit`、線圈與滑桿 `yarn` | 毛線球的顏色 |
| 針織帶 `band`、主要按鈕 `solid` | 主色 |
| 字 `ink`、`soft`、`onKnit`、`onBand`、`onSolid` | 從貓的顏色挑，不夠清楚就自動推深或推淺 |

使用者可以把貓調成任何顏色，所以**不要直接拿貓的顏色寫字**，用上面的欄位，或用 `PanelTheme.readable(on:_:_:)`。目標是字 7:1、次要的字 4.5:1。

## 怎麼改

**新增一個設定**（以開關為例）

1. `Settings.swift`：加 `Key`、`@Published` 變數（`didSet` 存檔），在 `init` 讀回來並檢查壞值。
2. `App.swift` 的 `apply()`：傳給 `desktop` 或 `brain`。
3. `PanelView.swift` 的 `tuning`：加一行 `toggle("名稱", "說明", $settings.xxx)`。現在是兩欄三列（記號占兩格），剛好放滿；名稱和說明各只有一行，寬度最多約 160 pt（說明約 13 個中文字、27 個英文字母）。

**新增一個分頁**

1. `PanelView.swift` 的 `PanelPage` 加一個 case，標題寫在翻譯檔的 `tab.<case>`。
2. 補上 `right`（內容）、`restore`（右上角按鈕）兩個 `switch`，漏掉會編譯失敗；說明寫在翻譯檔的 `hint.<case>` 和 `hint.<case>.paused`，七種語言都要。
3. 內容寫成新的 `PanelXxx.swift`。有滑桿就接 `dragging: drag`，拖曳時才不會一直重畫小圖。
4. `ControlPanel.snapshot` 加一行 `save(...)` 出截圖。
5. 右頁內寬只有 512 pt，超過會把整個面板推歪。目前三個分頁加「恢復」按鈕已接近滿，第四個放不下，要先縮短名稱或移走按鈕。

**其他**：加動作貼紙改 `PanelMotion.rows`；加一鍵體型改 `PanelPreset.all`；加常見毛色改 `CatPalette`；體型滑桿照 `Physique.groups` 自動產生，基本毛色照 `CoatTemplates.all`，都不用改面板。

**容易踩到的**

- 每個按鈕都要加 `.keyOperable(動作)`，不然鍵盤按不到。
- 點擊手勢不要直接掛在 `TextField` 上，會吃掉下一次點按鈕；掛在底色上（見 `StitchField`）。

## 截圖

```sh
swift build -c release
.build/release/CatCursor --cats cats --panel-shot preview/panel.png
```

不開視窗，輸出 20 張到 `preview/`，檔名結尾 `-dark` 是深色模式，加 `--lang en` 可以換語言：`cats/` 每隻貓的動作頁、`-shape` 體型頁、`-coat` 毛色頁、`panel-new` 新增頁、`panel-welcome` 第一次打開的引導、`panel-calico-coat` 新增的三花、`panel-paint` 畫花紋、`panel-paint-head` 拉近看頭、`panel-eyes` 左右眼不同色、`panel-collar` 項圈和鈴鐺。

截圖工具畫不出 Metal 圖層、系統輸入框和 AppKit 元件，所以 `still` 為真時會換成靜態的圖或文字。新元件用到這些時也要處理 `still`。

## 測試

```sh
scripts/check/panel.sh               # 全部，約一分鐘（含編譯約 25 秒）
scripts/check/panel.sh coat strip    # 只跑這兩項
```

最後一行寫幾項通過、幾項沒過，沒過的會列出來，結束碼是 1。完整紀錄在 `.build/check/panel-<項目>.txt`。`略過` 是螢幕鎖住或睡著時畫不出來，不算沒過。

| 項目 | 檢查什麼 | 檔案 |
|---|---|---|
| `actions` | 14 個動作、換貓、記號、開關、暫停、貓的大小、轉方向 | `testActions.swift` |
| `keys` | 只用鍵盤：Tab 走得到，空白鍵和方向鍵有作用 | `testActions.swift` |
| `shape` | 11 條滑桿、一鍵體型、每隻貓各記各的 | `testShape.swift` |
| `coat` | 新增 → 改色 → 花色 → 改名 → 刪除，包含存檔失敗 | `testCoat.swift` |
| `strip` | 四隻全部看得到、拉寬看到更多；很多隻時的箭頭、滾輪、＋、Esc | `testCoat.swift` |
| `window` | 選單列選單、開關視窗、拉大小、記憶體 | `testWindow.swift` |
| `colors` | 改色能完整還原、花色轉得到、文字對比、縮圖快取 | `testColour.swift` |
| `startup` | 開機自動啟動：第一次自動登記、關掉後不再打開、系統不允許時的說明。登入項目是假的 | `testStartup.swift` |
| `eyes` | 左右眼不同色：畫在對的那一眼、改和還原、匯出、存檔 | `testEyes.swift` |
| `collar` | 項圈和鈴鐺：戴上、換顏色、拿掉、還原、畫花紋時先拿掉、匯出、存檔 | `testCollar.swift` |
| `paint`、`brush` | 用畫筆畫花紋：整個操作流程；筆畫的位置準不準 | `testPaint.swift` |
| `fit`、`play` | 各種體型做每個動作，大貓都不超出預覽區 | `testFit.swift` |

檔案都在 `scripts/check/panel/`，共用工具在 `bench.swift`。

- **不會打擾使用者**：視窗透明，選單列圖示、垃圾桶、登入項目是假的，家目錄換成暫存資料夾。每一項最後都會檢查有沒有出現看得見的視窗、有沒有搶焦點。
- **照名稱找按鈕**：用輔助功能的名稱，例如 `b.tap("左手拍")`，移動版面不用改測試。新控制項要有 `accessibilityLabel` 或文字。
- **加一項檢查**：在對應的檔案寫 `ok(條件, "說明")`，條件最多等 2 秒。新的一組還要加進 `main.swift` 的 `switch` 和 `panel.sh` 的 `all`。

**要自己動手試的**（自動測會打擾使用者，或測不出來）：

- 真的滑鼠：拖曳順不順、滑過去的變化、打開面板會跑到最前面。
- 用注音輸入名字（會跳出選字窗）、⌘C 和 ⌘V（會動到剪貼簿）。
- 選單列上真的圖示、VoiceOver。
- 改設定後關掉 app 再打開，設定還在；改毛色和體型時，桌面的貓跟著變。

## 限制

- 拉大視窗時，右邊的紙不會變寬，也不會放大，多出來的高度留白。
- 名字最多 16 字，超過只留前 16 字（12/26 從 12 放寬，英文、西班牙文的毛色名稱比較長）。
- 只有畫花紋可以復原（⌘Z）。調顏色和體型沒有，只能恢復原本的樣子。
- `scripts/check.sh` 不含面板。改完面板要另外跑 `scripts/check/panel.sh`，再照上面的清單手動試。
- 用 Tab 走到滑桿時，方向鍵有作用，但系統的輔助功能不知道焦點在滑桿上，VoiceOver 可能不會念。
