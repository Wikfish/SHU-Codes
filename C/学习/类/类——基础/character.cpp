#include"character.h"

void monster::set_money(int a)
{
	int* p = &money;
	*p = a;
}
int monster::get_money()
{
	return money;
}
//类的函数分开声明和构造的时候，要加上“类名::”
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

string world::weather = "clean";
//静态的成员要以这种形式在类外进行初始化