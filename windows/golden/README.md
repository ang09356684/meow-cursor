# 比對用的標準答案

Mac 版跑出來的結果，讓 Windows 版確認動作和長相跟 Mac 版一樣。**不要手動改。** 只能在 Mac 上用 `scripts/golden.sh` 重做；改了動作、骨架、毛色或畫法之後要重做一次。

`.gz` 是壓縮過的 JSON，C# 用 `GZipStream` 讀。數字四捨五入到小數 5 位，座標和單位跟 Mac 版相同：y 往上，螢幕位置是 pt，姿勢以貓的站高為 1。

| 檔案 | 內容 | 用在哪一步 |
|---|---|---|
| `brain-std.json.gz`、`brain-max.json.gz`、`brain-min.json.gz` | 同一段假滑鼠跑完整個 `Brain`，每一格的輸入和輸出。體型分別是標準、全部最大、全部最小 | 2 |
| `rig.json.gz` | 從上面挑出的姿勢，和 `Rig` 算出來的 56 組數字 | 2 |
| `templates/<id>.json` | 13 種基本毛色，格式跟 `cats/*.json` 一樣，可以直接給 Windows 版讀 | 3 |
| `templates/sample.json` | 測試用的白貓：左右眼不同色（`eyeR`），加上用畫筆畫的花紋（`brush: true`），屁股、胸口、腳掌都有畫到。不是基本毛色，不要放進 app | 3 |
| `textures/<id>.png` | 三花、黑糖、粉圓、`sample` 的花紋貼圖，9 個部位 | 3 |
| `coats/<id>.png`、`coats/pose.json` | 13 種毛色、黑糖（`heitang`）、粉圓（`fenyuan`）、`sample` 站著的樣子，4 個角度 | 3 |
| `modes.png`、`modes.json` | 15 種動作各一格，畫的是三花 | 3 |
| `collar.png`、`collar.json` | 三花戴項圈和鈴鐺：只有項圈、換鈴鐺顏色、坐、趴、睡著、滾成球一半、滾成球、最大和最小的體型，共 10 格 | 項圈 |

## brain-*.json.gz

- `scale`：1 單位等於幾 pt。`hz`：每秒幾格，`dt` 固定是 `1/60`。`body`：體型的每一項倍率。
- `steps`：每一段的名稱、從第幾格開始、有幾格。只是方便找問題，不用餵給程式。
- `frames`：從第 0 格開始依序餵給**同一個** `Brain`，不能跳格，也不能中途重來。時間是 `格數 / 60`。

每一格是一個陣列：

| 位置 | 內容 |
|---|---|
| 0 | 輸入：`[x, y, 左鍵, 右鍵, 中鍵, 滾動, 音量變了, 系統忙碌]`，是非用 1 和 0 |
| 1 | 動作名稱（`Mode`） |
| 2 | `yaw`，弧度。差一整圈算相同 |
| 3、4 | `root` 的 x、y |
| 5、6 | 有沒有毛線球、毛線球轉的角度 |
| 7 | `clickAge`，沒有點擊是負數 |
| 8 | `active` |
| 9 | 特效：`[[種類, 出現幾秒], …]` |
| 10 | 姿勢的 47 個數字，順序就是 `Pose.swift` 裡 `v[0]` 到 `v[46]` |

## rig.json.gz

每一筆：`body` 和 `frame` 說明是哪個檔的哪一格；`yaw`、`time`、`pose` 是輸入；`uniforms` 是 `Rig.uniforms` 的 56 組 `[x, y, z, w]`；`head` 是 `headScreen`。

其他輸入固定：畫布 320×320，`unitsPerPixel` 是 `2.5 / 320`，`ink` 0.0164，`border` 0.0328，毛色是三花。

## 圖

- 都是透明背景，每格 320×320；`textures` 每格 512×512，是縮小過的。
- `coats`：由左到右是 `pose.json` 裡的 `yawDegrees`。姿勢、`ink`、`border` 也寫在那裡。
- `textures`：由左到右、由上到下是 `torso, head, legFL, legFR, legHL, legHR, tail, earL, earR`。
- 花紋是用 CoreGraphics 畫的，原點在左下、y 往上；Direct2D 的原點在左上，要上下翻過來才會跟這些圖一樣。
- `coats` 和 `modes.png` 是 0.3 版以前畫的。0.3 版改了省電的畫法，花紋和眼睛的交界差不到半個像素，看不出來，所以沒有換掉。現在重跑 `scripts/golden.sh` 會改到這 17 張圖，長相沒有改的話，還原它們就好。`collar.png` 是用新的畫法畫的。
- `modes`：每列 5 格，`modes.json` 寫著每一格是什麼動作、取自 `brain-std` 的第幾格。畫的時候 `time` 是 0。
- `collar`：每列 5 格，順序跟 `collar.json` 一樣。每一筆有 `collar`、`bell`、`bellColor`（`null` 是金色）、`body`、`pose`、`yawDegrees`，和算出來的 `uniforms`。戴著項圈時是 62 組，第 55 組的 w 是 1（只有項圈）或 2（有鈴鐺）；滾成球時項圈收起來，只有 56 組。畫的時候 `time` 是 0。
