#include "character.h"

void monster::set_money(int a)
{
    // 可以直接赋值，不需要使用指针
    money = a;

    // 如果坚持要用指针，应该这样写：
    // int* p = &money;
    // *p = a;
}

int monster::get_money()
{
    return money;
}

void fight(player p, monster m)
{
    if (p.damage >= m.defence)
    {
        cout << m.name << "被" << p.name << "干掉了！" << endl;
        cout << "掉落了" << m.get_money() << "钱" << endl;
    }
    else
    {
        cout << p.name << "被" << m.name << "干掉了！" << endl;
        cout << p.name << "死掉了" << endl;
        cout << "游戏结束" << endl;
    }
}