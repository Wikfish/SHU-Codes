#ifndef CHARACTER_H
#define CHARACTER_H

#include <string>
#include <iostream>
using namespace std;

class player
{
public:
    string name;
    int level;
    double damage;
};

class monster
{
public:
    string name;
    int level;
    double defence;

private:
    int money;

public:
    void set_money(int a);
    int get_money();
};

// Õ½¶·º¯ÊýÉùÃ÷
void fight(player p, monster m);

#endif // CHARACTER_H
