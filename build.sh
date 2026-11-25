#!/bin/bash
# Headless WebGL build (same Unity 2022.3.62f3 setup as the other game projects on this box)
cd /workspace/hell
xvfb-run -a /home/box/Unity/Hub/Editor/2022.3.62f3/Editor/Unity -batchmode -quit -nographics -projectPath /workspace/hell -executeMethod HellBuild.BuildWebGL -logFile /workspace/hell/build.log > /dev/null 2>&1
echo EXIT $?
grep -E "error CS|PRANK BUILD RESULT" /workspace/hell/build.log | sort -u | head -40
