#include "character.h"

int main()
{
    player p;
    p.name = "ÓÂÕß";
    p.level = 10;
    p.damage = 50.0;

    monster m;
    m.name = "¸ç²¼ÁÖ";
    m.level = 5;
    m.defence = 30.0;
    m.set_money(100);

    fight(p, m);

    return 0;
}