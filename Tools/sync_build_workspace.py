"""Copies the game from the Unity project ("Car Game") into the build workspace
("BuildWorkspace/UnityProject"), which keeps Unity's big cache so builds are fast.

Usage:  python Tools/sync_build_workspace.py

Copies these folders (and removes files that were deleted in "Car Game"):
  Assets/RoadSway                 the game
  Assets/GooglePlayGames          Google Play Games plugin (the leaderboard)
  Assets/ExternalDependencyManager  helper that comes with the plugin
  Assets/Plugins                  Android build files (Gradle template, Play Games manifest)
Unity's own .meta files that only exist in the workspace are kept.
"""
import filecmp
import os
import shutil

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(HERE, "..", "Car Game", "Assets")
TARGET = os.path.join(HERE, "..", "BuildWorkspace", "UnityProject", "Assets")
FOLDERS = ["RoadSway", "GooglePlayGames", "ExternalDependencyManager", "Plugins"]


def sync(name):
    copied = removed = 0
    src_root = os.path.join(SOURCE, name)
    dst_root = os.path.join(TARGET, name)
    for folder, _, files in os.walk(src_root):
        rel = os.path.relpath(folder, src_root)
        os.makedirs(os.path.join(dst_root, rel), exist_ok=True)
        for f in files:
            src = os.path.join(folder, f)
            dst = os.path.join(dst_root, rel, f)
            if not os.path.exists(dst) or not filecmp.cmp(src, dst, shallow=False):
                shutil.copy2(src, dst)
                copied += 1
    for folder, _, files in os.walk(dst_root):
        rel = os.path.relpath(folder, dst_root)
        for f in files:
            if f.endswith(".meta"):
                continue
            if not os.path.exists(os.path.join(src_root, rel, f)):
                os.remove(os.path.join(folder, f))
                removed += 1
    print(f"{name}: {copied} copied, {removed} removed")


for name in FOLDERS:
    if os.path.isdir(os.path.join(SOURCE, name)):
        sync(name)
