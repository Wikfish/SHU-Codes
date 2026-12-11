#include"character.h"
#include<iostream>

using namespace std;
int main()
{
	player A;
	A.name = "黑白大盗";
	A.damage = 999;
	monster B;
	B.name = "团子";
	B.defence = 100;
	B.set_money(50);
	fight(A, B);
	world C;
	world D;
	cout << "世界C的天气" << C.weather << endl;
	D.weather = "rain";
	cout << "世界D天气改变后世界C的天气" << C.weather << endl;
	world::weather = "snow";
	//以这种形式也可以修改这个变量
	cout << "改变类的天气后世界C的天气" << C.weather << endl;
	return 0;
}