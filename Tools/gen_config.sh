#!/bin/bash
# 重新生成 Luban 配置表代码和 bytes（客户端 + 服务端两个目标）。
# 改了 Configs/GameConfig/Defines/*.xml 或 Datas/**/*.json 后跑一次；
# party 表的数据改动还要同步 PartyLogic/PartyConfig.cs 的 Default 值（有测试逐字段核对）。

cd "$(dirname "$0")/../Configs/GameConfig" || exit 1

bash gen_code_bin_to_project.sh || exit 1
bash gen_code_bin_to_server.sh || exit 1

echo "配置表生成完成：客户端 → UnityProject/Assets/AssetRaw/Configs/bytes + GameProto/GameConfig"
echo "                服务端 → Server/GameConfig + Server/Hotfix/Config/GameConfig"
