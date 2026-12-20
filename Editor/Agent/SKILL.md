---
name: uniconfig-agent-http
description: >-
  通过 UniConfig 编辑器的本机 HTTP 接口创建、查询、修改和删除配置模块、表、字段和行，
  并生成 C#、导出配置。在用户要求用 LLM 改 UniConfig 配置，或提到 Agent 端口、
  /health、generate-csharp 时使用。
---

# UniConfig LLM Agent

服务只在 Unity 编辑器打开，并且 `UniConfig` → `Settings` 里勾选了 **开启 LLM Agent** 时可用。默认关闭。

先读 Unity 项目里与 `Assets` 同级的 `Config/config_mcp_url.json`，不要假定端口是固定值。

```json
{"url":"http://127.0.0.1:51234","enable":true}
```

- `enable` 为 `true` 时才能调用。
- `url` 是当前监听地址。`enable` 为 `false` 时不要发请求。
- 生成 C# 会触发编译和域重载。结束后再读一次这个文件，确认 `enable` 和 `url`。

```http
GET {url}/health
```

成功时：

```json
{
  "ok": true,
  "data": {
    "listening": true,
    "port": 51234,
    "preferredPort": 0,
    "temporaryPort": true
  }
}
```

之后所有请求都发到文件里的 `url`。只接受本机请求。

## 响应

成功：

```json
{ "ok": true, "data": {} }
```

失败：

```json
{ "ok": false, "error": "原因" }
```

| HTTP | 含义 |
| --- | --- |
| 200 | 成功 |
| 400 | 参数或单元格内容不合法 |
| 403 | 删除被用户取消，或 30 秒内没有确认 |
| 404 | 模块、表、字段、行或路径不存在 |
| 409 | 模块名、表名或字段名已存在 |

请求体是 JSON 对象。单元格值一律是字符串，写法与配置编辑器相同。

## 单元格写法

- 空单元格使用该类型默认值。
- 一维数组用英文逗号分隔，例如 `1,2,3`。
- `string[]` 同样用逗号分隔。元素含逗号时用双引号包起来，引号写成两个双引号，例如 `"a,b",c`、`"say ""hi"""`。
- `Range` 写成 `[min~max]`，例如 `[0~1]`。
- 二维数组行与行之间用分号，行内用逗号。
- 行号从 1 开始，与编辑器 `#` 列一致，不是 `tableId`。

## 接口

### 列出模块

`GET /modules`

`data` 是数组。每项包含 `name`、`exporter`、`tables`。表项包含 `name`、`misc`、`rowCount`。

### 创建模块

`POST /modules`

```json
{ "name": "ItemModule", "exporter": "UniConfig.Editor.ResourcesExporter" }
```

`exporter` 可省略。`name` 必须是合法标识符。

### 删除模块

`DELETE /modules/{module}`

会删除该模块下的全部表。需要用户在 Unity 里确认。

### 创建表

`POST /modules/{module}/tables`

```json
{ "name": "Skill", "misc": false }
```

表名必须全局唯一。普通表在开启自动 id 时会带上 `id` 字段。`misc` 为 true 时创建杂项表，列固定为 `name`、`type`、`value`、`remark`。

### 查询表结构

`GET /tables/{table}`

`data` 包含 `module`、`name`、`misc`、`tableId`、`rowCount`、`fields`。字段包含 `name`、`type`、`enumTypeFullName`、`remark`。`type` 是显示名，例如 `int`、`string[]`、`Range`。

### 删除表

`DELETE /tables/{table}`

需要用户确认。

### 添加字段

`POST /tables/{table}/fields`

```json
{
  "name": "attack",
  "type": "int",
  "enumTypeFullName": "",
  "remark": "攻击力"
}
```

`type` 可以是显示名（`int`、`string[]`、`Range`）或类型枚举名（`Int32`、`Array1D_String`）。自定义枚举把 `type` 设为 `enum`，并填写 `enumTypeFullName`。已有行会填上该类型的默认单元格。杂项表不能加字段。

### 修改字段

`PATCH /tables/{table}/fields/{field}`

可只给要改的项：`name`、`type`、`enumTypeFullName`、`remark`。改类型时，该列已有单元格重置为新类型默认值，并去掉该列约束。

### 删除字段

`DELETE /tables/{table}/fields/{field}`

同时删除该列数据和约束。自动 `id` 列不能删。需要用户确认。

### 查询行

`GET /tables/{table}/rows?offset=0&limit=100`

`limit` 最大 500。`data` 包含 `total`、`offset`、`rows`。每行包含 `row` 和 `values`。

### 追加行

`POST /tables/{table}/rows`

```json
{ "values": { "attack": "10", "name": "slash" } }
```

没给出的字段使用默认值。自动 `id` 和公式字段由编辑器写回，传入值会被忽略。成功时 `data.row` 是新行号。

### 修改行

`PATCH /tables/{table}/rows/{row}`

```json
{ "values": { "attack": "12" } }
```

只改给出的字段。

### 删除行

`DELETE /tables/{table}/rows/{row}`

需要用户确认。对话框会列出该行各字段文本。

### 生成 C#

`POST /generate-csharp`

```json
{ "ok": true, "data": { "path": "Assets/Scripts/Config/Cfg.g.cs", "waitingForCompile": true } }
```

`waitingForCompile` 为 true 时，等 Unity 编译结束再导出。

### 导出配置

`POST /export`

若还缺已编译的配置类型，会先走生成 C#，并返回 `waitingForCompile: true`。编译完成前不要把这次导出当成已经写出 `configs.bytes`。

## 建议顺序

1. 先读 `Config/config_mcp_url.json`。`enable` 为 `true` 时，再对其中的 `url` 做 `GET /health` 确认。
2. 创建模块、表和字段，再写入行。
3. `POST /generate-csharp`。
4. 若 `waitingForCompile` 为 true，等编译结束。
5. `POST /export`。

删除模块、表、字段、行时，Unity 可能弹窗。用户取消或 30 秒未确认，接口返回 403，数据不会删。不要立刻重试同一删除，除非用户要求再问一次。
