# 架構

原生 macOS（Swift + AppKit + Metal），沒有第三方套件。

## 為什麼這樣選

- **即時運算的骨架，不用預先算好的圖**：腳掌要拍到實際點擊的位置，貓要能朝任何角度。預先算圖一隻貓約 1,900 張（15 動作 × 8 方向 × 16 幀），改花紋要全部重算。
- **不沿用 desktop_pet 的 Tauri**：指標要跟手，原生視窗的延遲較低。
- **shader 用字串在執行時編譯**：不必另外安裝 Metal toolchain。

骨架、動作、體型的做法與修改步驟見 `docs/04_rig.md`。

## 座標

- 貓座標：+x 往前、+y 往左、+z 往上，地面 z = 0，1 單位約等於站高。
- 世界座標：x 往右、y 往遠處、z 往上；鏡頭俯角 27 度，正交投影。
- `yaw`：0 面向畫面右、-90 度面向觀眾、90 度背對。

## 檔案

- `Pose.swift`：姿勢＝一排數字（SIMD64），可直接相減相加做過場。
- `Animations.swift`：`Mode` 列出 15 種動作；`Anim.*` 是「時間 → 姿勢」的函式。
- `Rig.swift`：姿勢 → 骨架點（脊椎 3、頭 1、腿 4×3、尾 8、耳 2×3），腿用兩節 IK；打包成 shader 的 uniform。
- `Physique.swift`：體型參數（頭大小、腿長、胖瘦等 11 項倍率）與滑桿的名稱、範圍，做法見 `docs/04_rig.md`。
- `Shader.swift`：SDF 光線行進；膠囊與球平滑融合成身體，畫花紋、臉、外框、陰影。畫布切成小格，每格只算碰得到的部位，**改身體粗細時 `gather` 也要改**，見 `13_performance.md`。
- `L10n.swift`＋`locales/`：七種語言的介面文字，見 `10_languages.md`。
- `CatFile.swift`：匯出、匯入貓咪檔，見 `11_share_cats.md`。
- 毛色檔的 `eye` 是兩眼的顏色；左右眼不同色時多寫 `eyeR`，是貓自己的右眼，這時 `eye` 就是左眼。沒寫就是同色，舊檔不用改。
- 戴項圈的貓多寫 `collar`（顏色）；再寫 `"bell": true` 就掛鈴鐺，`bellColor` 是鈴鐺的顏色，沒寫就是金色。沒寫就是沒戴，畫出來跟以前一樣。做法見 `docs/04_rig.md`，面板的選項見 `docs/06_control_panel.md`。
- `CoatSkin.swift`、`CoatPaint.swift`、`PanelPaint.swift`：用畫筆改花紋，見 `12_paint_coat.md`。`CoatSkin` 用跟 `Shader.swift` 一樣的公式算滑鼠點在哪，**改身體形狀時兩邊要一起改**。
- `ReadmeArt.swift`、`ReadmePaint.swift`＋`scripts/readme.sh`：README 的動畫和截圖，`ReadmePaint.swift` 是畫花紋的那張。改了貓、動作或面板之後跑一次。
- `cats/`：墨墨和橘子，開發和測試用的範例貓，**不會打包進 app**。
- `my-cats/`：作者自己的四隻貓：黑糖、粉圓、芝麻、湯圓。截圖和圖示用的是黑糖和粉圓。**不會打包進 app**，連按兩下檔案才會加進去。
- `assets/AppIcon.icns`：app 圖示。
- `Coat.swift`＋`cats/*.json`：一隻貓的長相。`shapes` 是照片描下來的輪廓，載入時畫成每個部位一張貼圖（共 9 張）給 shader 取樣。
- `CoatTemplates.swift`：快速新增用的 13 種基本毛色。`CatLibrary.swift`：貓的清單（使用者自己的）、第一次打開時先放的那隻、改毛色的資料，做法見 `05_base_coats.md`。
- `PhotoCoat.swift`：照片 → `cats/<id>.json` 的工具（macOS Vision 去背與抓關節點，本機執行）。
- `Renderer.swift`：Metal 上螢幕與離屏輸出。
- `Desktop.swift`：桌面層主體（更新節奏、滑鼠輸入、畫貓與標記）。`DesktopCursor.swift` 藏游標與判斷形狀、`DesktopWindow.swift` 透明視窗、`DesktopVolume.swift` 音量監聽、`DesktopGuard.swift` 卡死保護、`DesktopNap.swift` 睡熟後的循環播放、`DesktopCover.swift` 貓被蓋住時換回系統游標、`DesktopVideo.swift` 判斷是不是在全螢幕看影片、`DesktopRemote.swift` 判斷是不是有人用遠端桌面控制。
- `Settings.swift`：設定與存檔。`ControlPanel.swift`：控制面板視窗與選單列。
- `PanelView.swift` 面板版面、`PanelShape.swift` 調整體型分頁與一鍵體型、`PanelStage.swift` 預覽與貓臉、`PanelMotion.swift` 動作按鈕清單、`PanelControls.swift` 滑桿與開關、`PanelCraft.swift` 毛線與針織、`PanelTheme.swift` 顏色（由貓的設定檔算出）、`PanelIcon.swift` 圖示。
- `scripts/check.sh`：自動檢查行為與極端體型。
- `scripts/golden.sh`：產生 `windows/golden/`，給 Windows 版比對用。改了動作、骨架、毛色或畫法之後跑一次。
- `scripts/build.sh`：打包成 `dist/Meow Cursor.app`，不安裝也不啟動。
- `Marker.swift`：點擊點標記與毛線球。`Effects.swift`：愛心、Zzz、喵、星星、抖動線、載入點。
- `Preview.swift`：`--preview <資料夾>` 輸出 8 方向圖與動作表。

改 uniform 順序時，`Rig.swift` 的索引和 `Shader.swift` 開頭的 `#define` 要一起改。

## 花紋座標（cats/*.json 的 `shapes`）

- `torso`：[沿脊椎 -0.1 到 1.5：0 臀、1 肩、1.4 後腦；繞身體角度：0 背脊、+90 左側、±180 肚子]
- `head`：[左右角度（+ 是貓的左邊）；上下角度（+ 往上）]，單位是度。眼睛在 ±28 度
- `head` 加 `space: "front"`：正面平面座標 [左右, 上下]（身體單位），鼻子約在 [0, -0.048]，畫鼻子嘴邊的小斑用。口鼻是突出的，畫面上會比填的數字往外放大約 1.18 倍，描的時候要先除以 1.18。鼻子最後畫，會蓋住底下的花紋，含輪廓約佔 x ±0.032、y -0.026 到 -0.069。卡通的眼睛又大又低，鼻子旁的斑要對準鼻子來畫，照照片的距離往上畫會跑到兩眼中間。用 `preview/<id>-face.png` 核對
- `legFL/FR/HL/HR`：[0 大腿根、1 腳掌；角度 0 外側、90 前、-90 後、180 內側]
- `earL/earR`：[0 根部、1 尖端；-1 內側緣、+1 外側緣]
- `tail`：[0 根部、1 尖端；不用]
- `pts` 是封閉輪廓，`line`＋`width` 是線條；由上往下依序畫，後面蓋前面；`clip: true` 只畫在主色塊上；`fur` 是毛邊程度。`brush: true` 是畫筆畫的，位置可以超出上面的範圍，用來畫圓頭（屁股、胸口、大腿根、腳掌），見 `12_paint_coat.md` 第 4 節；手寫花紋時不要加。

**外型（全部的貓共用，在 `Rig.swift` 與 `Shader.swift`）**：大頭、楔形臉（下巴窄、口鼻往前突）、折成 V 形的大耳殼（任何角度都有寬度）、身體與腿偏修長。脖子在 `Rig.swift` 依「胸口到頭」的方向多拉長 0.045，姿勢檔裡的 `head` 是拉長前的位置；`girth` 變大（縮成球）時自動不拉。

**後頸怎麼畫**：站姿看得到的範圍是 `torso` u 0.85–1.32（再往上被頭擋住）。脖子往上折，背脊側的 u 會從約 0.87 直接跳到約 1.15，只畫在中間的花紋看不到，輪廓要跨過這段。後腦的花紋畫在 `head`，左右角度 ±135–180。

**左右的定義**：貓自己的左右。貓面向畫面左邊時，看到的是牠的**左**側。
`desktop_pet/runs/<id>/pet_request.json` 的 `pet_notes` 把身體左右側寫反了，只信「facing LEFT/RIGHT」那半句，並以照片為準。

## 桌面整合與實測結果

藏游標、讀滑鼠、更新節奏、用到的私有功能、CPU 用量、哪些測過哪些沒測，都在 `08_desktop.md`。Windows 的對照在 `09_mac_windows.md`。
