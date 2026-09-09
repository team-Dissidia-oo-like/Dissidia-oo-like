---
name: git-worktree-parallel-sessions
description: Dissidia-oo-likeリポジトリでClaude Codeが作業する際は、メインの作業ディレクトリ直下ではなく用意されたgit worktreeロースター(キャラクター名で命名)のいずれかに割り当てて作業する運用ルール。ロースター一覧・命名規則・新規作成/使い回し/後片付けの手順を扱う。チケット作業に着手する際、複数チケット・複数セッションを並行して進めたい場合、「worktreeで作業して」と指示された場合に使う。
---

# git worktreeによる並行セッション運用

## 基本方針

- Claude Codeがこのリポジトリで実際にファイルを編集する作業は、メインの作業ディレクトリ(`C:\Users\ozu12\gitclone\Dissidia-oo-like`直下)ではなく、下記ロースターのworktreeのいずれかに割り当てて行う(2026-09-09運用変更。単一セッションでの作業であってもメイン直下ではなくworktree側で行う)。
- 複数チケット・複数セッションを同時に進める場合は、ロースターの中から空いているworktreeを選んで割り当てる。全て使用中でさらに並行作業が必要になった場合のみ、新規worktreeを追加する(下記「新規worktreeの追加」参照)。

## worktreeロースター

現在用意されているworktree一覧。実体は`git worktree list`で確認できる状態と一致させること。

| 名前 | ブランチ | 備考 |
|---|---|---|
| investigate-159-lifetimescope | worktree-investigate-159-lifetimescope | 命名規則変更前からの運用中worktreeのため、リネームせずそのまま維持 |
| koishi | worktree-koishi | |
| marisa | worktree-marisa | |
| reimu | worktree-reimu | |
| flandre | worktree-flandre | |
| remilia | worktree-remilia | |

割り当て済みのチケット/用途が分かるよう、実際に使い始めたら「備考」欄に対応するチケットIDなどを記載してこのファイルを更新する。使い終えて空いたら備考欄を空に戻す。

## 命名規則

- 新規に追加するworktreeの名前は、チケットIDやタスク内容ではなく、ユーザーの好きなキャラクターの固有名詞を使う(`claude --worktree`省略時の自動生成名や、タスク内容に由来する名前は使わない)。
- ブランチ名は`worktree-<名前>`、作業ディレクトリは`.claude/worktrees/<名前>/`とする。
- 既存のworktree(`investigate-159-lifetimescope`など)は、命名規則が変わったことを理由にリネームしない。

## 作成手順

新規worktree作成時は次のように行う(originを最新化してから作る)。

```
git fetch origin -p
git worktree add .claude/worktrees/<名前> -b worktree-<名前> origin/develop
```

特定のチケットブランチ(`ticket/<ID>`)で作業したい場合は、作成後にそのworktree内でそのブランチへcheckoutし直す。`.claude/worktrees/`は`.gitignore`対象(このリポジトリでは追加済み)。

## 使い回しの注意(Unity案件特有)

worktreeごとに`Library/`が空の状態から始まり、初回起動時に丸ごと再インポートが走る。プロジェクト規模的に待たされるため、頻繁に作り直さずロースター内のworktreeを使い回す運用にする。

## 後片付け

- セッション終了時に変更が残っていればworktreeを残すか削除するか確認される。非対話実行(`-p`)ではこの確認が出ないため、不要になったworktreeは`git worktree remove`で手動掃除する。
- ロースターから完全に外す(今後も使わない)場合は、上記の表からも行を削除する。

## 新規worktreeの追加

ロースターの本数で並行作業を賄えなくなったら、新しいキャラクター名をユーザーに確認してから追加する。名前は必ずユーザーに選んでもらい、Claude側で勝手に決めない。
