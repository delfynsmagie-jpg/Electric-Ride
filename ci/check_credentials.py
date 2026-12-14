#!/usr/bin/env python3
"""Checks the format of the Unity secrets without ever printing them (the repository and
its logs are public), cleans the usual phone-keyboard mistakes (spaces, capital letter
in the e-mail) and hands them to the licence action as masked base64 variables."""
import base64
import os
import sys

user_raw = os.environ.get("U", "")
pwd_raw = os.environ.get("P", "")

problems = []
print("UNITY_USERNAME present:", bool(user_raw))
print("UNITY_PASSWORD present:", bool(pwd_raw))
if not user_raw:
    problems.append("le secret UNITY_USERNAME est vide ou absent")
if not pwd_raw:
    problems.append("le secret UNITY_PASSWORD est vide ou absent")

user = user_raw.strip()
pwd = pwd_raw.strip("\r\n")
print("username: spaces or line breaks around it:", user != user_raw)
print("username: looks like an e-mail address:", "@" in user and "." in user.split("@")[-1])
print("username: contains capital letters (fixed automatically):", user != user.lower())
print("password: line break at the end (fixed automatically):", pwd != pwd_raw)
print("password: starts or ends with a space:", pwd != pwd.strip())
if user and "@" not in user:
    problems.append("UNITY_USERNAME doit être l'adresse e-mail du compte Unity, pas le pseudo")

if problems:
    for p in problems:
        print(f"::error::{p}")
    sys.exit(1)

user = user.lower()
b64u = base64.b64encode(user.encode()).decode()
b64p = base64.b64encode(pwd.encode()).decode()
print(f"::add-mask::{b64u}")
print(f"::add-mask::{b64p}")
with open(os.environ["GITHUB_ENV"], "a", encoding="utf-8") as env:
    env.write(f"UNITY_USERNAME_BASE64={b64u}\n")
    env.write(f"UNITY_PASSWORD_BASE64={b64p}\n")
print("Credentials format OK")
