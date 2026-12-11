#include <iostream>
#include <cstdlib>
#include <ctime>
#include "2-3BT.h"   // 你的 B 树头文件

using namespace std;

int main() {
    Tree btree;
    int choice, key, num;
    bool running = true;

    cout << "=== B 树测试程序 ===" << endl;

    while (running) {
        cout << "\n请选择操作：\n"
            << "1. 生成树（随机插入键）\n"
            << "2. 删除树（清空）\n"
            << "3. 添加键\n"
            << "4. 删除键\n"
            << "5. 显示树\n"
            << "0. 退出\n"
            << "输入选项：";
        cin >> choice;

        switch (choice) {
        case 1: { // 生成树：随机插入若干键
            cout << "请输入要生成的键数量：";
            cin >> num;
            if (num <= 0) {
                cout << "数量必须大于0。" << endl;
                break;
            }
            // 清空原有树
            btree = Tree();  // 假设 Tree 有合适的拷贝/移动或直接重建
            srand(time(nullptr));
            cout << "随机插入的键：";
            for (int i = 0; i < num; ++i) {
                key = rand() % 100;  // 0~99 随机数
                cout << key << " ";
                if (!btree.AddKey(key)) {
                    // 如果重复，可能插入失败（根据你的实现）
                    // 这里简单忽略失败
                }
            }
            cout << endl << "树已生成。" << endl;
            break;
        }
        case 2: // 删除树（清空）
            btree = Tree();   // 重新构造空树，原树析构
            cout << "树已清空。" << endl;
            break;
        case 3: { // 添加键
            cout << "请输入要添加的键值：";
            cin >> key;
            if (btree.AddKey(key)) {
                cout << "键 " << key << " 添加成功。" << endl;
            }
            else {
                cout << "键 " << key << " 添加失败（可能已存在）。" << endl;
            }
            break;
        }
        case 4: { // 删除键
            cout << "请输入要删除的键值：";
            cin >> key;
            if (btree.DelKey(key)) {
                cout << "键 " << key << " 删除成功。" << endl;
            }
            else {
                cout << "键 " << key << " 删除失败（未找到）。" << endl;
            }
            break;
        }
        case 5: // 显示树
            cout << "当前 B 树结构：" << endl;
            if (!btree.Show()) {
                cout << "空树。" << endl;
            }
            break;
        case 0: // 退出
            running = false;
            cout << "程序结束。" << endl;
            break;
        default:
            cout << "无效选项，请重新输入。" << endl;
        }
    }
    return 0;
}