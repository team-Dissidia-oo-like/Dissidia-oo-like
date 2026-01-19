# スクリプトの設計書

各スクリプトの変数の受け渡しが複雑になってきたため、ここで全体の構成を整理する。

# 各スクリプトファイルの挙動

## システムスクリプト
### CursorArow
* カーソルとなるObjectの保存
* 十字キーによるCursorIndexの変動パターンの変更
* 決定ボタンの入力を取得
* CursorIndexをUIに紐づける
    * Indexが変わったら、カーソルを移動させる

### CursorMaster
* CursorArowの
”十字キーによるCursorIndexの変動パターンの変更”
の変更するパターンを指定する

### MenuAbstract
* cursorのMenuとなるために継承させる抽象クラス
* 自オブジェクトの画像の変換
* 決定ボタンを押した際の挙動を記述する抽象メソッドを設定

### MenuDataList
* CursorのmenuをDictonary<string,GameObject[]>として保存する
* Awakeで"home","charactorList"のMenuを登録する

### MemberSetting
* charactorListで選択したキャラクター名を保存するためのArray（nameArray）を設定
* Iconを選択した際に、そのIconのIndexとGameObjectを取得する
* charactorListを選択した際に、そのキャラクターのNameをnameArrayに保存
* Icon のname変数にも *↑* のデータを保存

## パーツとなるスクリプト
アタッチしたオブジェクトごとに変数の内容が違う。

### Icon : menuAbstrant
1. MemberSettingに自身のIndexとObjectを送信
2. cursorArowに次のカーソルとなるオブジェクトを送信
3. cursorMaterから、カーソルを変換するパターンをcharacterListに変換
4. cursorArowのIndexを初期化し、反映

### E_Icon : menuAbstract
現在、機能は未実装

### CharactorIcon : menuAbstract

# クラス図
## ノードの意味
<table>
<th>可視性</th><th>意味</th><th>効果</th>
<tr><td>＋</td><td>Public</td><td>パッケージ外からでも使える</td></tr>

<tr><td>ー</td><td>Private</td><td>そのクラス内でしか使えない</td></tr>

<tr><td>＃</td><td>Protected</td><td>親子関係同士のクラス両方</td></tr>

<tr><td>~</td><td>Package</td><td>パッケージ内ならどこでも使える</td></tr>
</table>

## 矢印の意味

|関係の種類|Mermaid|説明|
|--|--|--|
継承（Inheritanc）|	--> |あるクラス（子クラス）が別のクラス（親クラス）の属性や<br>操作（メソッド）を受け継ぐ関係|
実現（Realization）|..\|>	|クラスがインターフェースや抽象クラスで定義された操作を実装する関係<br>select()を実行したときに変化を及ぼすクラス|
合成（Composition）|--*	|全体-部分の強い結合。全体削除時、部分も削除される|
集約（Aggregation）|--o	|全体-部分の関係。部分は独立して存在可能。|
関連（Association）|-->	|クラス間の関連を表す。方向付き。|
リンク (Link)|--|単純な関連。実線で表現。|
依存（Dependency）|	..>	|クラスが別のクラスを使用する。疎結合。|

# 次やること
以下の設計を簡潔にする。

デリゲートなどを使って後から見ても使えるようにする。
# 新CurosorSystem
```mermaid
classDiagram 

class MenuAbstract{
    - Sprite OnImage
    - Sprite OffImage

    # select()
}
class Submit{
    # select()
}
class Icon{
    - int myIndex
    # select()
}
class C_Icon{
    + int iconIndex
    - int myIndex
    - string myName
    # select()
    
}
class BackButton{
    # select()
}
class E_Icon{
    - int myIndex
    # select()
}
class E_Info{
    - int myIndex
    # select()
}
class sgt_CursorControl{
    + int cursorIndex
    - MenuAbstract[] menu
    
    + setMenu(string,MenuAbstract[],int)
    - doSelect(int)indexの #select を発火する
}
class dd_sgt_GameMaster{
    - string[] members
    + setMember(int , string)
}
 
class sgt_CM-Key{
    - string cm_key
    - int iconIndex
    - setIconIndex(int)
    + changeKey(string)updateKeyを発火
    + get_Key()return => string
}

class sgt_MenuManager{
    - int iconIndex
    - MenuAbstract[] menu
    + updateKey(string)keyに応じてmenuを変更する
    + setName(string)
}

MenuAbstract --> Submit
Submit <.. sgt_CursorControl

MenuAbstract --> Icon
Icon <.. sgt_CursorControl
Icon --|> sgt_CM-Key
Icon --|> sgt_MenuManager

MenuAbstract --> E_Icon
E_Icon  <.. sgt_CursorControl
E_Icon --|> sgt_CM-Key 
E_Icon --|> sgt_MenuManager

MenuAbstract --> BackButton
BackButton  <.. sgt_CursorControl
BackButton --|> sgt_CM-Key 

MenuAbstract --> C_Icon 
C_Icon <.. sgt_CursorControl
C_Icon --|> sgt_CM-Key 
C_Icon --|> sgt_MenuManager : setName()

sgt_MenuManager --|> dd_sgt_GameMaster

MenuAbstract --> E_Info 
E_Info <.. sgt_CursorControl
E_Info --|> sgt_CM-Key 


sgt_CM-Key <--> sgt_MenuManager : keyを監視
sgt_CM-Key ..> sgt_MenuManager : 必要ならばsetIconIndex()
sgt_CursorControl <|-- sgt_MenuManager : setMenu()

```


# 戦闘システム
3D空間で戦闘描写を行う。

virtualCameraの使用を検討。
## 用意する変数
* プレイヤーサイドのキャラクターのステータス
    * 基礎ステータス
        * HP
        * 攻撃
        * 防御
        * 素早さ
        * 7つの属性耐性（火・水・雷・風・土・光・闇）
        * 会心率
        * 回避率
    * 各種アビリティの残り使用回数
    * バフ・デバフ

* エネミーサイドのキャラクターのステータス
    * 基礎ステータス
        * HP
        * 攻撃
        * 防御
        * 素早さ
        * 7つの属性耐性（火・水・雷・風・土・光・闇）
        * 会心率
        * 回避率
    * 各種アビリティ
    * バフ・デバフ

* UI用の変数
    * カーソルIndex
    * コマンドメニューの座標
        * 現在見えているメニューの識別
    * アニメーションの最中に立つフラグ