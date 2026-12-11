#include<vector>
#include<iostream>
#include"Sort.hpp"
using namespace std;
void PrintArray(const vector<int>& v) {
	for (size_t i = 0; i < v.size(); i++) {
		if (i > 0) cout << " ";
		cout << v[i];
	}
	cout << endl;
}

int main() {
	int n;
	cout << "请输入元素个数 n: ";
	cin >> n;

	vector<int> arr(n);
	cout << "请输入 " << n << " 个元素（用空格分隔）: ";
	for (int i = 0; i < n; i++) {
		cin >> arr[i];
	}

	cout << "排序前: ";
	PrintArray(arr);

	ShellSort(arr);

	cout << "排序后: ";
	PrintArray(arr);

	return 0;
}
