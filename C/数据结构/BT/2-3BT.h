#pragma once
struct Node {
	int keys[3];
	int size = 0;
	Node* sons[4] = { nullptr };
	bool isLeaf = true;
	void AddKey(int v, Node* rightSon);
	
};

class Tree {
public:
	Node* root = nullptr;

	Tree() {}
	~Tree();

	bool AddKey(int v);
	bool DelKey(int v);
	bool Show();
private:
	bool Splite(Node* father, Node* cur);
private:
};