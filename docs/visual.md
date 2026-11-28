# Visual Design: tap to hop with growing boots

**Concept-Derived Visual Tags**: #white-cyclorama-diorama, #oversized-telescoping-boots, #shatter-on-release

## 1. Visual Concept

白い箱庭で、大きすぎる長靴が伸びる。

撮影用の白いホリゾント (床から奥の壁へ曲面でつながる背景) の上で、色の付いた小さな模型が動く。
模型は表面の模様を持たない単純な形で、色そのものが役割を表す。
光は 1 灯の平行光源と柔らかい環境光で、影とくぼみの陰 (SSAO) が形と接地を伝える。
カメラは少し見下ろす長い焦点距離で、遠近は弱く、模型を眺める距離感にする。

## 2. Color Palette

| Role | Color | Hex | Usage |
|:---|:---|:---|:---|
| Stage | 紙の白 | #EDE8DF | 床と奥の壁 (ホリゾント)。影を受ける面 |
| Ink | 炭の黒 | #111216 | 天井のトゲ、踏めない殻、文字。「黒くとがったものは触れると死ぬ」 |
| Protagonist | 葉の緑 | #47C266 | カエル。画面で唯一の黄緑系 |
| Reward | 金 | #FFC83D | ブーツの段階のベルト (長さが得点の倍率)、越えた印、得点の表示、踏んだ時の火花 |
| Boots | 革の茶 | #8B5A2B | カエルに大きすぎる長靴。底は濃い茶 #4A2E17、口の折り返しは明るい茶 #B07A45 |
| Threat family | 殻の色 | 下表 | かたつむりの性質。どれも高彩度で、紙の白と炭の黒の両方から浮く |

| かたつむり | 殻 | Hex |
|:---|:---|:---|
| ゆっくり | 青 | #4F7CFF |
| 速い | 橙 | #FF8A1F |
| 止まる | 桃 | #E94FB0 |
| 突進 | 赤 | #E8233A |
| 踏めない | 黒 + 金属のトゲ | #111216 |

## 3. Object Rendering Specifications

- **カエル**: SDF の丸い体、上に飛び出した大きな目、白いお腹。待機中は呼吸でわずかに膨らむ。跳ぶと進む向きに傾いて縦に伸び、着地で潰れる (着地硬直の長さだけ潰れが戻る)。
- **ブーツ**: カエルが履かされているような、大きすぎる革の長靴が 2 本。押し始めると弾んで現れ、筒が入れ子で伸び、上端の折り返しにカエルの後ろ足が収まる。段階の境目に金のベルトが巻かれ、段階が上がるたびにベルトが光る。離すと革と金の破片になって砕け散る。
- **かたつむり**: 殻の色を暗くした体と、色の殻。体は進む間に波打ち、目の柄が揺れる。止まると目が引っ込み、殻の上に残り時間の点が並ぶ。突進する赤は、止まっている間に震えて赤く光り始め、突進中は後ろに残像を引く。踏めない黒は、殻に金属のトゲが生えている。
- **天井のトゲ**: 炭の黒の梁に、同じ黒の四角錐が並ぶ。

## 4. Background & Environment

- 床と奥の壁は 1 枚のホリゾントで、継ぎ目が無い。奥へ行くほど霧で白に溶ける。
- 遊ぶ面の手前と奥には何も置かず、中央を空ける。
- プレイ時間に合わせて一日が進む (200 秒で一周): 夜明けの桃色の低い光 → 昼の白い高い光 → 午後の暖かい光 → 夕焼けの橙の低い光と長い影 → 青い時間の月明かり。光の向きと色、ホリゾントの色、奥の壁の太陽 (青い時間は月) が変わる。いちばん難しい時間帯が夕焼けから青い時間に重なり、難しさの進みを文字無しで伝える。太陽は遊ぶ面に重ならない高さに置く。

## 5. Feedback Effects

| Event | Visual Response | Tag Reference |
|:---|:---|:---|
| 押し始める | カエルが一度沈み、長靴が弾んで現れる | #oversized-telescoping-boots |
| ブーツを伸ばす | 長靴が伸び、段階の金のベルトが光る。トゲに近づくとトゲが赤く光り、カエルが小刻みに震える | #oversized-telescoping-boots |
| 離す | 長靴が革と金の破片になって砕ける。カエルが伸びて飛び出す。L4 以上で跳ぶと、飛んでいる間に金の粉を残す | #shatter-on-release |
| 赤が突進する | 止まっている間は震えて赤く光り、突進中は後ろに半透明の残像を引く | #white-cyclorama-diorama |
| 越える | 越えたかたつむりの上に金の点が灯る。カエルの上の数が大きくなる | #oversized-telescoping-boots |
| 踏む | かたつむりが平たく潰れ、殻が殻の色の破片に砕ける。床に輪が広がる。カエルが潰れてから伸びて跳ね上がる | #shatter-on-release |
| 着地して得点 | 金の数字が弾け、破片が得点の表示へ飛ぶ。数が多いほど大きく、画面が揺れる | #oversized-telescoping-boots |
| 現れる予告 | 出てくる画面の端に、殻の色の丸と内向きの矢印が脈打ち、外側の点の輪で現れるまでの時間を見せる | #white-cyclorama-diorama |
| ゲームオーバー | 時間が止まり、白く飛ぶ光と放射状の黒い線。カエルが灰色になり、回りながら画面の下へ落ちる | #shatter-on-release |

## 6. Relationship with Visual Tags

- **#white-cyclorama-diorama**: SUPERHOT の白い世界と Mini Motorways の地図の清潔さから。白い舞台にすると、役割の色だけが目に入る。
- **#oversized-telescoping-boots**: このゲームだけの要素。カエルに大きすぎる長靴が伸び、倍率を金のベルトの数として見せる。
- **#shatter-on-release**: SUPERHOT の砕ける敵から。離した瞬間とゲームオーバーを、同じ砕ける言葉でつなぐ。

## 7. AI-Generated Look Suppression Rules

### 7.1 Visual Hierarchy Rules

- Protagonist: 緑のカエルと革の長靴。画面で唯一の緑と、唯一の縦に伸びる形。
- Threat: 床を這う、色の殻のかたつむり。黒くとがった天井のトゲと、踏めない黒いトゲの殻。
- Reward: 金。ブーツの段階のベルト、越えた印、得点。
- 2-second recognition check: 白い床の上で、伸びた長靴に乗った緑の点が、色の殻の列を見下ろしている。

### 7.2 Limits on Familiar Template Symbols

- Adopted familiar elements (max 2): 踏んで倒す (配管工のゲームの文法)、天井のトゲ。
- Replaced unique element: ジャンプ台やばねの代わりに、伸びて砕ける大きすぎる長靴。

### 7.3 UI-Independent Feedback

| Event | Non-UI visual response | Intensity (Low/Med/High) |
| :---- | :--------------------- | :----------------------- |
| Score | 着地で金の数字と破片が弾け、越えた数が多いほど大きい | Med〜High |
| Damage | 時間停止、白い閃光、放射状の黒い線、灰色になって落ちる | High |
| Near miss | トゲの手前で離した時、トゲが一瞬光り、ブーツの最上段の帯が強く光る | Med |

### 7.4 Composition and Gaze Guidance

- Initial focal point: 画面下 3 分の 1 の床の上のカエル。
- Visual flow: 床のかたつむりの列 → 伸びる金の柱 → 上の黒いトゲ → 軌跡の着地点 → 床。
- Anti-center-clutter implementation: 得点は上端、トゲの梁より上に置く。床の手前と奥には何も置かない。演出の破片は短く消す。
