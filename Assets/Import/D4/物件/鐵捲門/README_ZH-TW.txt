OMDB｜鐵捲門逐格動畫

40×100、40×140、40×180、40×220 共四種尺寸。
每組透明 RGBA PNG 維持原始尺寸與上方燈號、捲箱位置。

1. 完全收起：retracted_green.png，綠燈固定常亮。
2. 往下展開：Extend_8f，依 frame_01 至 frame_08 播放一次。
   第一格為收起的綠燈，其餘各格為展開中的紅燈閃爍。
3. 完全展開：Extended_Red_Blink_8f，依 frame_01 至 frame_08 無限循環。
4. 收回：Extend_8f 倒序播放 frame_08 至 frame_01，最後停在綠燈。

兩組逐格各提供 8 張獨立 PNG、4×2 Sprite Sheet、8×1 Strip 與 GIF。
每格建議 100 ms（10 FPS），遊戲中可依機關速度調整。
preview_full_cycle.gif 與 preview_all_shutters.gif 為動作示意。
Sprite Sheet 的格子固定為原始大小，切圖時請保持每格 Top/Center 對齊。
