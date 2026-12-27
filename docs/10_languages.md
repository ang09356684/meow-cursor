# 多語言

![英文介面](images/panel-english.png)

介面支援七種語言：繁體中文、简体中文、English、日本語、ไทย、한국어、Español。預設跟著系統，使用者可以隨時換，不用重開。

## 翻譯放在哪裡

```
locales/<語言>.lproj/Localizable.strings   介面文字（鍵 = 翻譯）
locales/<語言>.lproj/InfoPlist.strings     Finder 與系統設定裡的 app 名稱（每種語言都是 Meow Cursor，不翻譯）
```

- 語言代號：`zh-Hant`、`zh-Hans`、`en`、`ja`、`th`、`ko`、`es`。這是 macOS 標準的格式，打包時整個複製到 app 的 `Contents/Resources`，所以「系統設定 → 一般 → 語言與地區 → 應用程式」也能替這個 app 單獨指定語言（要重開 app）。
- 程式裡只寫鍵：`tr("tab.actions")`；有參數時寫 `tr("cat.pick", cat.name)`，翻譯裡用 `%@`，兩個以上用 `%1$@`、`%2$@`，順序可以照各語言調。
- 查不到時先用中文；連中文都沒有就直接顯示鍵，一眼看得出漏了哪個。
- 鍵的分組寫在翻譯檔的註解裡。幾組是照資料的 id 組出來的：`action.<動作>`、`trigger.<動作>`、`shape.<欄位>`、`coat.<毛色 id>`、`color.<顏色>`、`swatch.<欄位>`、`collar.<選項>`、`marking.<花色>`。
- `marking.` 後面是中文（例如 `marking.白襪子`），因為那是存在使用者貓咪設定檔裡的 `group`，改了舊檔會對不上。照片做的貓可能有自己取的名稱，查不到就顯示原文。

## 用哪種語言

`L10n.swift`：`Language` 是支援的語言，`L10n.language` 是現在用的。

1. 使用者在面板或選單列選過，就用那個（設定 `language`，存 `zh-Hant`、`en`…）。
2. 沒選過就照系統的語言順序，挑第一個有支援的。中文看用哪種字：台灣、香港、澳門是繁體，中國、新加坡是簡體。
3. 都沒有就用英文。

切換的地方有兩個，用同一個 `LanguageMenu`：面板「試試動作」頁右上角的地球按鈕、選單列選單的「語言」。每個選項都用那個語言自己的文字寫，並配地球圖示，看不懂現在的語言也找得到。

換語言時 `Settings.language` 的 `didSet` 更新 `L10n.choice`，面板右半邊用 `.id(L10n.language)` 整頁重建，選單每次打開都重新產生，「喵！」對話框也會換。

不翻譯的：app 名稱 Meow Cursor、使用者取的貓名、開發用的指令輸出（`--new-cat`、`--sim`、檢查）。沒取名字就新增的貓，用當時語言的毛色名稱。

## 版面與字型

- 手寫字型每種語言不同，在 `PanelType.hands`：繁體和簡體中文手札體、英西 Chalkboard、日文筑紫圓體、韓文 BM Jua、泰文 Sukhumvit，都是 macOS 內建，沒裝就往後退。
- 貓名可能跟介面不同語言，`PanelType.hand(size, name)` 會挑一個每個字都有的字型。
- 名稱欄的寬度用 `PanelType.room(...)` 照這個語言最長的字算，剩下的給滑桿。
- 根部設了 `.typesettingLanguage`，日文漢字才會用日文字形。
- 長的「喵！」會縮小，對話框才不會超出桌面那塊畫布。

翻譯長度參考：動作名稱約 11 個英文字母、觸發方式約 14 個、頁面上方的說明一行 80 個以內。

## 改翻譯、加語言

- 改字：直接改 `.strings`，重新打包。動作、毛色、分頁的名稱和「開機自動啟動」也寫在 README 裡，要一起改。
- 加一條：七個檔案都要加，漏了檢查不會過。
- 簡體中文不是照字轉的，用詞也換成當地的：滑鼠指標是「鼠标指针」、檔案是「文件」、新增是「添加」、結束是「退出」、賓士貓是「礼服猫」。引號用“ ”。
- 加語言：複製一個 `.lproj` 翻好 → `Language` 加一個 case 和名稱 → `PanelType.hands` 挑字型 → 寫一份 README（見下一節）。

## README

每種語言一份，跟介面支援的語言一樣：英文是 `README.md`（GitHub 首頁顯示的就是它），繁體中文是 `README.zh-Hant.md`，其他是 `README.<語言>.md`，第一行互相切換。

- 七份的內容和順序相同，**改一份要七份一起改**。
- 動作、毛色、分頁、開關的名稱照翻譯檔寫，動作的分組標題是說明用的，不用跟面板一樣；macOS、Windows 的按鈕名稱照系統的寫法。泰文的 Windows 安全警告沒查到官方寫法，所以附上英文。
- 面板截圖每種語言一套，由 `scripts/readme.sh` 產生；截圖裡的貓名在 `ReadmeArt.names`，加語言時也要加。

## 檢查

```bash
scripts/check/panel.sh language
```

會查：七個檔案的鍵和 `%@` 數量一致、程式用到的鍵都有、沒有用不到的鍵、介面程式沒有寫死的中文、每種語言每一頁都沒有漏翻或把版面擠歪、選單和視窗跟著換、設定記得住；简体中文裡沒有繁體字；七份 README 的名稱跟翻譯檔一樣、圖和連結沒有斷、下載連結是現在的版本。「喵！」對話框會不會超出畫布在 `scripts/check.sh` 的 `react`。打包好的 app 會跟著系統語言，用 `-AppleLanguages "(ja-JP)"` 逐一試過六種（简体中文還沒試），法文會退回英文。

看畫面：`.build/release/CatCursor --cats cats --lang es --panel-shot preview/es/p.png`。

翻譯（含日、泰、韓、西、简体中文的 README）是 Claude 寫的，還沒有請母語人士看過。
