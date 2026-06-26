#!/usr/bin/env python3
"""
OfflineExecutor - Python AI 规划器（可选钩子）。

协议（与 C# PythonAiPlanner 配合）：
  stdin  <- 一行 JSON: {"task":{"id","name","description","metadata"}}
  stdout -> 一行 JSON: [{"operationType":"ui|file|system|api","action":"...","parameters":{...}}, ...]

本脚本是“AI 规划”的占位实现：用关键词规则把自然语言意图拆成 step，
真实场景下可在此处调用 LLM（OpenAI / 本地模型）替换 plan_with_rules。
无第三方依赖，仅用标准库，保证离线可跑。
"""
import json
import sys


def plan_with_rules(task: dict) -> list:
    """根据任务描述关键词产出 step。真实场景可替换为 LLM 调用。"""
    desc = (task.get("description") or "").lower()
    name = (task.get("name") or "").lower()
    text = f"{name} {desc}"
    steps = []

    if "greet" in text or "你好" in text or "hello" in text:
        steps.append({
            "operationType": "file",
            "action": "write",
            "parameters": {"path": "out/greeting.txt", "content": "Hello from Python AI planner!"},
        })

    if "list" in text and "file" in text:
        steps.append({
            "operationType": "system",
            "action": "run",
            "parameters": {"command": "ls -la"},
        })

    if "type" in text or "输入" in text:
        steps.append({
            "operationType": "ui",
            "action": "keyboard_type",
            "parameters": {"text": "planned-by-python"},
        })

    if "ping" in text or "api" in text:
        steps.append({
            "operationType": "api",
            "action": "get",
            "parameters": {"url": "http://localhost:18080/echo?msg=python", "timeoutMs": 5000},
        })

    if not steps:
        # 兜底：至少写一个文件，证明链路打通
        steps.append({
            "operationType": "file",
            "action": "write",
            "parameters": {"path": "out/from_python.txt", "content": "python planner fallback"},
        })
    return steps


def main() -> int:
    raw = sys.stdin.readline()
    if not raw:
        print("[]", flush=True)
        return 0
    try:
        payload = json.loads(raw)
    except json.JSONDecodeError as e:
        print(f"python ai_planner: invalid JSON: {e}", file=sys.stderr)
        return 1

    task = payload.get("task", {})
    steps = plan_with_rules(task)
    print(json.dumps(steps, ensure_ascii=False), flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
