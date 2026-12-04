# 展場排行榜

- 從標題開始第一天。遊戲記錄到第四天工廠 3-20 的出口。
- 通關時可直接登記暱稱、回標題，或繼續玩第五天。
- 標題左下方與暫停選單都有「排行榜」。同一趟可在選單補登記一次。
- 玩家在開跑時取得輪次。連線逾時時，遊戲會再試兩次。送出的暱稱和時間會在同輪顯示。斷線時，已確認送出的登記保存在本機，等網路恢復後重試。

## 展場電腦

- 已有部署及設定檔時，把同一份 `Leaderboard.json` 複製到各台電腦的 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Unity Stage\`，重開遊戲。
- 此檔案包含展場共用金鑰，請透過團隊的私下管道傳到各台展場電腦。

## 首次部署

1. 開啟 [展場試算表](https://docs.google.com/spreadsheets/d/1v1r_QJJx6S-5UtWpyHpbvpkBJG8z7styQ4Bx4nTIUeY/edit)。保留試算表的編輯權限給工作人員。
2. 從「擴充功能 → Apps Script」開啟專案。程式來源是 [Code.gs](../Tools/Leaderboard/Code.gs)。首次部署前，在編輯器執行 `setupLeaderboard` 並完成 Google 授權。
3. 在 Apps Script 的「專案設定 → 指令碼屬性」新增 `LeaderboardKey`。使用一組長的隨機值，填入各台展場電腦的設定檔。Google 帳號由主辦方管理。
4. 部署為「網頁應用程式」。執行身分選擇部署者。請把網頁應用程式的存取設為「任何人」，讓各台遊戲可用共用密鑰連線。複製結尾為 `/exec` 的部署網址。 [Google 的 Apps Script 部署說明](https://developers.google.com/apps-script/guides/web)
5. 每台 Windows 電腦將 `Leaderboard.json` 放在 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Unity Stage\`。若 Build 的公司名稱或產品名稱不同，使用該 Build 對應的資料夾。重開遊戲後用排行榜確認能讀到輪次。

```json
{
  "endpoint": "https://script.google.com/macros/s/部署識別碼/exec",
  "key": "與 LeaderboardKey 相同的值"
}
```

## 開新一輪

- 等上一輪玩家完成開跑，再在「輪次」分頁底部新增一列。A 欄填新的輪次 ID，例如 `g-eight-02`。B 欄填顯示名稱，例如「G-EIGHT 第二輪」。
- ID 以英文字母開頭，後面可用英文字母、數字、底線及連字號。每個 ID 使用一次。
- 最後一列是目前輪次。開著排行榜的電腦約每 15 秒更新一次，也可以直接按「更新排行榜」。
- 上一輪已開跑或已排隊的成績仍會進入原輪次。工作人員可在「成績」分頁依輪次 ID 查閱。

## 現場驗收

- 至少用兩台設定完成的電腦開啟排行榜，確認輪次名稱一致。
- 在第一台從第一天正式遊玩至第四天，輸入測試暱稱並登記。在第二台更新排行榜，確認暱稱與用時。
- 新增另一個輪次。先確認兩台都讀到新輪次，再檢查舊成績仍可在試算表查到。
- 開跑時若顯示連線錯誤，確認網路、部署網址、密鑰和 Google 授權後重開遊戲。遊戲可照常試玩。
