# スクリプトの設計書

各スクリプトの変数の受け渡しが複雑になってきたため、ここで全体の構成を整理する。

# 各スクリプトファイルの挙動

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

デリゲートなどを使って後から見ても使えるようにする。
# 略称の説明
|略称|正式名称|
|--|--|
|sgt|singleton|
|dd|don't destroy|
# CurosorSystem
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

# 略称の説明
|略称||正式名称|
|--|--|--|
|sgt|->|singleton|
|dd|->|don't destroy|
|abs|->|abstract|

# キャラクター周りの関係性
```mermaid
classDiagram

class abs_Parameter{
    - string name
    - int hp
    - float attack
    - float defense
    - float speed
    - float criticalProbability
    - float avoid
    - Dictionary<string,float> resistance 

    + SetParameter()
    + GetParameter()   
}

class abs_Ability{
    - string abilityName
    - int ammo
    - string physicsElement
    - string element

    + AbilityAct()
    + AbilityInfo()
}

class abs_Effect{
    - string effectName
    - string type
    - string level
    - int remaining

    + TurnProgress()
    + EffectInfo()
    + EffectAct()
}

class Charactor{
    - Parameter parameter
    - List<Ability> abilitis
    - Effect[] effects

    # AblityUse(string abilityName)
}
class Parameter_A{set()
}
class Ability_A{set()
}
class Ability_B{set()
}
class Effect_A{set()
}
class Effect_B{set()
}
class Effect_C{set()
}

abs_Parameter ..|> Parameter_A
abs_Ability ..|> Ability_A
abs_Ability ..|> Ability_B
abs_Effect ..|> Effect_A
abs_Effect ..|> Effect_B
abs_Effect ..|> Effect_C

Parameter_A --> Charactor
Ability_A --> Charactor
Ability_B --> Charactor
Effect_A --> Charactor
Effect_B --> Charactor
Effect_C --> Charactor

```
## わかりずらいので解説
それぞれの抽象クラス(abs)を継承したインスタンスクラスを生成し、それらを集結させて1つのCharactorインスタンスとする。

アビリティや効果(Effect)の種類は千差万別。土台だけ抽象クラスで用意して、中身はそれぞれのインスタンスに記入する。

# アビリティ発動のメカニズム
実際にユーザーが触る部分は、Charactorクラス。つまり、アビリティ発動関数を発火するのもCharactorクラス。
## アビリティ発動に必要な最低限の情報
 - 自身の攻撃力
 * 相手の守備力
 - アビリティの攻撃力
## 取得方法

### 1. 自身の攻撃力
**自身の攻撃力** はCharactorクラスに格納しているため、自クラス内で完結。

### 2. 相手の守備力
次に **相手の守備力** は、後に作る予定のEnemyクラスから **相手の守備力** を参照する。

具体的には、後に Singleton で作る予定の BattleManagerクラス のtarget(Type:Enemy)やallEnemies(Type:List\<Enemy>)から敵の情報(Type:Enemy)を取得する
 
### 3. アビリティの攻撃力
Abilityクラス内で設定し、参照する。

## つまりどうするか？
抽象クラスAbilityに新たに関数を追加すればおｋ

# アビリティ発動周辺のスクリプト設計
アビリティのリストはCharactorクラスに格納されている

何とかしてGameObjectに各々のアビリティのデータを持たせて表示させたい

アビリティ用のScriptableObjectを用意し、アビリティのスクリプトをアタッチする

## やりたいことを整理
1. そのターンの行動順を抽選
2. 速い方から見ていき、敵と味方で分岐をする
    * 今回は味方だった場合を開発する
3. そのキャラクターのアビリティリストが表示される
4. アビリティリストからアビリティを選択する
    * ↑ここの部分を作る

## アビリティリストのカーソルシステム設計

