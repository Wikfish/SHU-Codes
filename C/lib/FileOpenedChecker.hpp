#pragma once
#include<fstream>
#include<stdexcept>
#include<vector>
#include<string>
void file_is_opened(const std::vector<std::ifstream>& vec) {
	for (size_t i = 0; i < vec.size(); i++) {
		if (!vec[i].is_open()) {
			throw std::runtime_error("Error:Failed to open file at index " + std::to_string(i));
		}
	}
}